#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.Item;
using Content.Shared.Containers;
using Content.Shared.Item;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Storage;

public sealed class StorageTest : GameTest
{
    [SidedDependency(Side.Server)] private ItemSystem _sItem = default!;
    [SidedDependency(Side.Server)] private SharedStorageSystem _sStorage = default!;

    /// <summary>
    /// Can an item store more than itself weighs.
    /// In an ideal world this test wouldn't need to exist because sizes would be recursive.
    /// </summary>
    [Test]
    public async Task StorageSizeArbitrageTest()
    {
        var pair = Pair;
        var server = pair.Server;

        var protoManager = server.ResolveDependency<IPrototypeManager>();
        var entMan = server.ResolveDependency<IEntityManager>();
        var compFact = server.ResolveDependency<IComponentFactory>();

        var itemSys = entMan.System<SharedItemSystem>();

        await server.WaitAssertion(() =>
        {
            foreach (var proto in protoManager.EnumeratePrototypes<EntityPrototype>())
            {
                if (!proto.TryComp<StorageComponent>(out var storage, compFact) ||
                    storage.Whitelist != null ||
                    storage.MaxItemSize == null ||
                    !proto.TryComp<ItemComponent>(out var item, compFact))
                    continue;

                Assert.That(itemSys.GetSizePrototype(storage.MaxItemSize.Value).Weight,
                    Is.LessThanOrEqualTo(itemSys.GetSizePrototype(item.Size).Weight),
                    $"Found storage arbitrage on {proto.ID}");
            }
        });
    }

    /// <summary>
    /// Tests that prototypes are not using multiple container fill components at the same time.
    /// </summary>
    [Test]
    public async Task NoMultipleContainerFillsTest()
    {
        var pair = Pair;
        var compFact = pair.Server.ResolveDependency<IComponentFactory>();

        Assert.Multiple(() =>
        {
            foreach (var (proto, _) in pair.GetPrototypesWithComponent<ContainerFillComponent>())
            {
                Assert.That(!proto.HasComp<EntityTableContainerFillComponent>(compFact), $"Prototype {proto.ID} has both {nameof(ContainerFillComponent)} and {nameof(EntityTableContainerFillComponent)}.");
            }
        });
    }

    [Test]
    [Description("Tests that entities with no specified max size start with sane values.")]
    [RunOnSide(Side.Server)]
    public async Task ValidDefaultStorageSizeTest()
    {
        var uid = SSpawn(null);
        var storage = SEntMan.AddComponent<StorageComponent>(uid);
        Assume.That(storage.MaxItemSize, Is.Null);

        var allSizes = SProtoMan.EnumeratePrototypes<ItemSizePrototype>().ToList();
        allSizes.Sort();

        using (Assert.EnterMultipleScope())
        {
            var defaultSize = _sStorage.GetMaxItemSize((uid, storage));
            Assert.That(defaultSize, Is.Not.Null, "MaxItemSize for a default storage entity without ItemComponent was null.");
            Assert.That(SProtoMan.HasIndex<ItemSizePrototype>(defaultSize), Is.True, "MaxItemSize for a default storage entity without ItemComponent returned an invalid prototype.");

            var item = SEntMan.AddComponent<ItemComponent>(uid);

            // Assign each size, check the max item size of the entity vs. the previous one.
            ProtoId<ItemSizePrototype>? lastSize = null;
            foreach (var size in allSizes)
            {
                _sItem.SetSize(uid, size, item);
                var oldSize = lastSize ?? size;
                Assert.That(_sStorage.GetMaxItemSize((uid, storage)).ID, Is.EqualTo(oldSize), $"Unexpected size returned from GetMaxItemSize for size \"{size.ID}\"");
                lastSize = size;
            }
        }
    }
}
