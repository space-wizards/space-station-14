#nullable enable
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server.Materials;
using Content.Shared.Materials;
using Content.Shared.Materials.OreSilo;
using Content.Shared.Power.EntitySystems;
using Robust.Shared;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Materials;

[TestOf(typeof(OreSiloSystem))]
public sealed class OreSiloPvsTest : GameTest
{
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: TestLongRangeOreSilo
  parent: MachineMaterialSilo
  components:
  - type: OreSilo
    range: 200
";

    private static readonly EntProtoId PlayerProto = "MobHuman";
    private static readonly EntProtoId SiloProto = "TestLongRangeOreSilo";
    private static readonly EntProtoId LatheProto = "Autolathe";
    private static readonly ProtoId<MaterialPrototype> SteelMaterial = "Steel";

    public override PoolSettings PoolSettings => new()
    {
        Connected = true,
        Dirty = true,
    };

    private static bool IsInClientPvs(IEntityManager cEntMan, NetEntity netEnt)
    {
        return cEntMan.TryGetEntityData(netEnt, out _, out var meta)
               && (meta.Flags & MetaDataFlags.Detached) == MetaDataFlags.None;
    }

    [Test]
    public async Task TestOreSiloSentWhenLinkedClientInPvs()
    {
        await CreateTestMap();
        await Server.WaitPost(() => Server.CfgMan.SetCVar(CVars.NetPVS, true));
        await RunTicksSync(5);

        var nearCoords = TestMap.GridCoords;
        var farSiloCoords = new EntityCoordinates(TestMap.Grid, new Vector2(100, 0));
        var farPlayerCoords = new EntityCoordinates(TestMap.Grid, new Vector2(-100, 0));

        EntityUid player = default;
        EntityUid lathe = default;
        EntityUid silo = default;
        NetEntity netLathe = default;
        NetEntity netSilo = default;

        await Server.WaitPost(() =>
        {
            var mapSys = SEntMan.System<SharedMapSystem>();
            var matStorage = SEntMan.System<MaterialStorageSystem>();
            var powerReceiver = SEntMan.System<SharedPowerReceiverSystem>();

            mapSys.SetTile(TestMap.Grid, new Vector2i(100, 0), new Tile(1));

            player = SEntMan.SpawnAtPosition(PlayerProto, nearCoords);
            lathe = SEntMan.SpawnAtPosition(LatheProto, nearCoords);
            silo = SEntMan.SpawnAtPosition(SiloProto, farSiloCoords);

            powerReceiver.SetNeedsPower(silo, false);
            matStorage.TryChangeMaterialAmount(silo, SteelMaterial, 500);

            netLathe = SEntMan.GetNetEntity(lathe);
            netSilo = SEntMan.GetNetEntity(silo);

            Assert.That(ServerSession, Is.Not.Null);
            Server.PlayerMan.SetAttachedEntity(ServerSession!, player);
        });

        await RunTicksSync(10);

        await Client.WaitPost(() =>
        {
            Assert.That(IsInClientPvs(CEntMan, netLathe), Is.True);
            Assert.That(IsInClientPvs(CEntMan, netSilo), Is.False);
        });

        await Server.WaitPost(() =>
        {
            var msg = new ToggleOreSiloClientMessage(netLathe);
            SEntMan.EventBus.RaiseLocalEvent(silo, msg);
            Assert.That(SEntMan.GetComponent<OreSiloComponent>(silo).Clients, Does.Contain(lathe));
        });

        await RunTicksSync(10);

        await Client.WaitPost(() =>
        {
            Assert.That(IsInClientPvs(CEntMan, netSilo), Is.True);
            var cMatStorage = CEntMan.System<SharedMaterialStorageSystem>();
            Assert.That(cMatStorage.GetMaterialAmount(ToClientUid(lathe), SteelMaterial), Is.EqualTo(500));
        });

        await Server.WaitPost(() => SEntMan.System<SharedTransformSystem>().SetCoordinates(player, farPlayerCoords));
        await RunTicksSync(10);

        await Client.WaitPost(() =>
        {
            Assert.That(IsInClientPvs(CEntMan, netLathe), Is.False);
            Assert.That(IsInClientPvs(CEntMan, netSilo), Is.False);
        });

        await Server.WaitPost(() => SEntMan.System<SharedTransformSystem>().SetCoordinates(player, nearCoords));
        await RunTicksSync(10);

        await Client.WaitPost(() => Assert.That(IsInClientPvs(CEntMan, netSilo), Is.True));

        await Server.WaitPost(() =>
        {
            var msg = new ToggleOreSiloClientMessage(netLathe);
            SEntMan.EventBus.RaiseLocalEvent(silo, msg);
        });

        await RunTicksSync(10);

        await Client.WaitPost(() =>
        {
            Assert.That(IsInClientPvs(CEntMan, netLathe), Is.True);
            Assert.That(IsInClientPvs(CEntMan, netSilo), Is.False);
        });
    }
}
