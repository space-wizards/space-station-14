using Content.Server.Atmos.Components;
using Content.Server.Stunnable;
using Content.Server.Temperature.Systems;
using Content.Server.Damage.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.Alert;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.EntitySystems;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.IgnitionSource;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Rejuvenate;
using Content.Shared.Temperature;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.FixedPoint;
using Content.Shared.Timing.Systems;
using JetBrains.Annotations;
using Robust.Server.Audio;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.Atmos.EntitySystems;

public sealed partial class ServerFlammableSystem : FlammableSystem
{
    [Dependency] private ActionBlockerSystem _actionBlockerSystem = default!;
    [Dependency] private AtmosphereSystem _atmosphereSystem = default!;
    [Dependency] private StunSystem _stunSystem = default!;
    [Dependency] private TemperatureSystem _temperatureSystem = default!;
    [Dependency] private DamageableSystem _damageableSystem = default!;
    [Dependency] private AlertsSystem _alertsSystem = default!;
    [Dependency] private FixtureSystem _fixture = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;

    [Dependency] private EntityQuery<InventoryComponent> _inventoryQuery = default!;
    [Dependency] private EntityQuery<PhysicsComponent> _physicsQuery = default!;

    private static readonly TimeSpan UpdateTime = TimeSpan.FromSeconds(1);

    private readonly Dictionary<Entity<FlammableComponent>, float> _fireEvents = new();

    private const int FirestackEnergy = 37500; // joules release when on fire

    public override void Initialize()
    {
        UpdatesAfter.Add(typeof(AtmosphereSystem));

        Subs.SubscribeWithRelay<FlammableComponent, ExtinguishEvent>(OnExtinguishEvent);
    }

    private void OnExtinguishEvent(Entity<FlammableComponent> ent, ref ExtinguishEvent args)
    {
        // You know I'm really not sure if having AdjustFireStacks *after* Extinguish,
        // but I'm just moving this code, not questioning it.
        TryExtinguish(ent.AsNullable());
        AdjustFireStacks(ent, args.FireStacksAdjustment, ent.Comp);
    }

    [SubscribeLocalEvent]
    private void OnMeleeHit(Entity<IgniteOnMeleeHitComponent> ent, ref MeleeHitEvent args)
    {
        foreach (var entity in args.HitEntities)
        {
            if (!TryComp<FlammableComponent>(entity, out var flammable))
                continue;

            var component = ent.Comp;
            AdjustFireStacks(entity, component.FireStacks, flammable);
            if (component.FireStacks >= 0)
                Ignite(entity, args.Weapon, flammable, args.User);
        }
    }

    [SubscribeLocalEvent]
    private void OnIgniteLand(Entity<IgniteOnCollideComponent> ent, ref LandEvent args)
    {
        RemCompDeferred<IgniteOnCollideComponent>(ent);
    }

    [SubscribeLocalEvent]
    private void IgniteOnCollide(Entity<IgniteOnCollideComponent> ent, ref StartCollideEvent args)
    {
        var component = ent.Comp;
        if (!args.OtherFixture.Hard || component.Count == 0)
            return;

        var otherEnt = args.OtherEntity;

        if (!TryComp(otherEnt, out FlammableComponent? flammable))
            return;

        //Only ignite when the colliding fixture is projectile or ignition.
        if (args.OurFixtureId != component.FixtureId && args.OurFixtureId != SharedProjectileSystem.ProjectileFixture)
        {
            return;
        }

        flammable.FireStacks += component.FireStacks;
        Ignite(otherEnt, ent, flammable);
        component.Count--;

        if (component.Count == 0)
            RemCompDeferred<IgniteOnCollideComponent>(ent);
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<FlammableComponent> ent, ref MapInitEvent args)
    {
        var component = ent.Comp;
        component.NextUpdate = _timing.CurTime + UpdateTime;

        // Sets up a fixture for flammable collisions.
        // TODO: Should this be generalized into a general non-hard 'effects' fixture or something? I can't think of other use cases for it.
        // This doesn't seem great either (lots more collisions generated) but there isn't a better way to solve it either that I can think of.

        if (!TryComp<PhysicsComponent>(ent, out var body))
            return;

        _fixture.TryCreateFixture(ent, component.FlammableCollisionShape, component.FlammableFixtureID, density: 0,
            hard: false, collisionMask: (int)CollisionGroup.FullTileLayer, body: body);
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<FlammableComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = TryIgniteFromHotSource(ent, args.Used, args.User);
    }

    [SubscribeLocalEvent]
    private void OnExtinguishActivateInWorld(Entity<ExtinguishOnInteractComponent> ent, ref ActivateInWorldEvent args)
    {
        var component = ent.Comp;
        if (args.Handled || !args.Complex)
            return;

        if (!TryComp(ent, out FlammableComponent? flammable))
            return;

        if (!flammable.OnFire)
            return;

        args.Handled = true;

        if (!_useDelay.TryResetDelay(ent.Owner, true))
            return;

        _audio.PlayPvs(component.ExtinguishAttemptSound, ent);

        if (_random.Prob(component.Probability))
        {
            AdjustFireStacks(ent, component.StackDelta, flammable);
        }
        else
        {
            _popup.PopupEntity(Loc.GetString(component.ExtinguishFailed), ent);
        }
    }

    [SubscribeLocalEvent]
    private void OnCollide(Entity<FlammableComponent> ent, ref StartCollideEvent args)
    {
        var otherUid = args.OtherEntity;
        var flammable = ent.Comp;
        // Collisions cause events to get raised directed at both entities. We only want to handle this collision
        // once, hence the uid check.
        if (otherUid.Id < ent.Owner.Id)
            return;

        // Normal hard collisions, though this isn't generally possible since most flammable things are mobs
        // which don't collide with one another, shouldn't work here.
        if (args.OtherFixtureId != flammable.FlammableFixtureID && args.OurFixtureId != flammable.FlammableFixtureID)
            return;

        if (!flammable.FireSpread)
            return;

        if (!TryComp(otherUid, out FlammableComponent? otherFlammable) || !otherFlammable.FireSpread)
            return;

        if (!flammable.OnFire && !otherFlammable.OnFire)
            return; // Neither are on fire

        // Both are on fire -> equalize fire stacks.
        // Weight each thing's firestacks by its mass
        var mass1 = 1f;
        var mass2 = 1f;
        if (_physicsQuery.TryComp(ent, out var physics) && _physicsQuery.TryComp(otherUid, out var otherPhys))
        {
            mass1 = physics.Mass;
            mass2 = otherPhys.Mass;
        }

        // Get the average of both entity's firestacks * mass
        // Then for each entity, we divide the average by their mass and set their firestacks to that value
        // An entity with a higher mass will lose some fire and transfer it to the one with lower mass.
        var avg = (flammable.FireStacks * mass1 + otherFlammable.FireStacks * mass2) / 2f;

        // bring each entity to the same firestack mass, firestack amount is scaled by the inverse of the entity's mass
        SetFireStacks(ent, avg / mass1, flammable, ignite: true);
        SetFireStacks(otherUid, avg / mass2, otherFlammable, ignite: true);
    }

    [SubscribeLocalEvent]
    private void OnIsHot(Entity<FlammableComponent> ent, ref IsHotEvent args)
    {
        args.IsHot = ent.Comp.OnFire;
    }

    [SubscribeLocalEvent]
    private void OnTileFire(Entity<FlammableComponent> ent, ref TileFireEvent args)
    {
        var tempDelta = args.Temperature - ent.Comp.MinIgnitionTemperature;

        _fireEvents.TryGetValue(ent, out var maxTemp);

        if (tempDelta > maxTemp)
            _fireEvents[ent] = tempDelta;
    }

    [SubscribeLocalEvent]
    private void OnRejuvenate(Entity<FlammableComponent> ent, ref RejuvenateEvent args)
    {
        TryExtinguish(ent.AsNullable());
    }

    [SubscribeLocalEvent]
    private void OnResistFireAlert(Entity<FlammableComponent> ent, ref ResistFireAlertEvent args)
    {
        if (args.Handled)
            return;

        Resist(ent, ent);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnAttacked(Entity<FlammableComponent> ent, ref AttackedEvent args)
    {
        TryIgniteFromHotSource(ent, args.Used, args.User);
    }

    /// <summary>
    /// Extinguishes an entity if it can be extinguished.
    /// </summary>
    [PublicAPI]
    [Obsolete("Use TryExtinguish(Entity<FlammableComponent>) instead.")]
    public void Extinguish(EntityUid uid, FlammableComponent? flammable = null)
    {
        // Maintaining prior resolve behavior.
        if (!Resolve(uid, ref flammable))
            return;

        TryExtinguish((uid, flammable));
    }

    [SubscribeLocalEvent]
    private void OnDamageChanged(Entity<IgniteOnHeatDamageComponent> ent, ref DamageChangedEvent args)
    {
        var component = ent.Comp;
        // Make sure the entity is flammable
        if (!TryComp<FlammableComponent>(ent, out var flammable))
            return;

        // Make sure the damage delta isn't null
        if (args.DamageDelta == null)
            return;

        // Check if its' taken any heat damage, and give the value
        if (args.DamageDelta.DamageDict.TryGetValue("Heat", out FixedPoint2 value))
        {
            // Make sure the value is greater than the threshold
            if (value <= component.Threshold)
                return;

            // Ignite that sucker
            flammable.FireStacks += component.FireStacks;
            Ignite(ent, ent, flammable);
        }
    }

    private bool TryIgniteFromHotSource(Entity<FlammableComponent> ent, EntityUid hotSource, EntityUid user)
    {
        var isHotEvent = new IsHotEvent();
        RaiseLocalEvent(hotSource, isHotEvent);

        if (!isHotEvent.IsHot)
            return false;

        Ignite(ent.Owner, hotSource, ent.Comp, user);
        return true;
    }

    public void Resist(EntityUid uid,
        FlammableComponent? flammable = null)
    {
        if (!Resolve(uid, ref flammable))
            return;

        if (!flammable.OnFire || flammable.Resisting || !_actionBlockerSystem.CanInteract(uid, null))
            return;

        flammable.ResistCompleteTime = _timing.CurTime + flammable.ResistTime;

        _popup.PopupEntity(Loc.GetString("flammable-component-resist-message"), uid, uid);
        _stunSystem.TryUpdateParalyzeDuration(uid, flammable.ResistTime);
    }

    public override void Update(float frameTime)
    {
        // process all fire events
        foreach (var (flammable, deltaTemp) in _fireEvents)
        {
            // 100 -> 1, 200 -> 2, 400 -> 3...
            var fireStackMod = Math.Max(MathF.Log2(deltaTemp / 100) + 1, 0);
            var fireStackDelta = fireStackMod - flammable.Comp.FireStacks;
            var flammableEntity = flammable.Owner;
            if (fireStackDelta > 0)
            {
                AdjustFireStacks(flammableEntity, fireStackDelta, flammable);
            }
            Ignite(flammableEntity, flammableEntity, flammable);
        }
        _fireEvents.Clear();

        var curTime = _timing.CurTime;

        // TODO: This needs cleanup to take off the crust from TemperatureComponent and shit.
        var query = EntityQueryEnumerator<FlammableComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var flammable, out _))
        {
            if (curTime < flammable.NextUpdate)
                continue;

            flammable.NextUpdate += UpdateTime;

            // Check if we finished resisting.
            if (curTime > flammable.ResistCompleteTime)
                flammable.ResistCompleteTime = null;

            // Slowly dry ourselves off if wet.
            if (flammable.FireStacks < 0)
            {
                flammable.FireStacks = MathF.Min(0, flammable.FireStacks + 1);
                DirtyField(uid, flammable, nameof(FlammableComponent.FireStacks));
            }

            if (!flammable.OnFire)
            {
                _alertsSystem.ClearAlert(uid, flammable.FireAlert);
                continue;
            }

            _alertsSystem.ShowAlert(uid, flammable.FireAlert);

            if (flammable.FireStacks > 0)
            {
                var air = _atmosphereSystem.GetContainingMixture(uid);

                // If we're in an oxygenless environment, put the fire out.
                if (air == null || air.GetMoles(Gas.Oxygen) < 1f)
                {
                    TryExtinguish((uid, flammable));
                    continue;
                }

                var source = EnsureComp<IgnitionSourceComponent>(uid);
                IgnitionSourceSystem.SetIgnited((uid, source));

                _temperatureSystem.ChangeHeat(uid, FirestackEnergy * flammable.FireStacks, false);

                var ev = new GetFireProtectionEvent();
                // let the thing on fire handle it
                RaiseLocalEvent(uid, ref ev);
                // and whatever it's wearing
                if (_inventoryQuery.TryComp(uid, out var inv))
                    _inventory.RelayEvent((uid, inv), ref ev);

                _damageableSystem.TryChangeDamage(uid, flammable.Damage * flammable.FireStacks * ev.Multiplier, interruptsDoAfters: false);

                AdjustFireStacks(uid, flammable.FirestackFade * (flammable.Resisting ? 15f : 1f), flammable, flammable.OnFire);
            }
            else
            {
                TryExtinguish((uid, flammable));
            }
        }
    }
}
