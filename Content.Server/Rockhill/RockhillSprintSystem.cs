using Content.Shared.Actions;
using Content.Shared.Bed.Components;
using Content.Shared.Bed.Sleep;
using Content.Shared.Buckle.Components;
using Content.Shared.Climbing.Components;
using Content.Shared.Gravity;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Rockhill;
using Content.Shared.Standing;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;

namespace Content.Server.Rockhill;

public sealed class RockhillSprintSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedGravitySystem _gravity = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly StandingStateSystem _standing = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RockhillSprintComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<RockhillSprintComponent, RockhillSprintActionEvent>(OnSprint);
        SubscribeLocalEvent<RockhillSprintComponent, RefreshMovementSpeedModifiersEvent>(OnRefresh);
    }

    public static float Capacity(int endurance, int athletics = 0) =>
        (Math.Clamp(endurance, 1, 20) + Math.Max(0, athletics)) * 10f;

    public static float EnergyCapacity(int endurance, int athletics = 0) => Capacity(endurance, athletics) * 10f;

    public static float RecoveryMultiplier(float energy, float maximum) =>
        0.2f + 0.8f * Math.Clamp(energy / maximum, 0f, 1f);

    // Translate the old life-tick rates to SS14 seconds. Ground sleep refills in 450 s.
    public static float RestRecoveryFraction(bool sleeping, bool bed) =>
        (bed ? (sleeping ? 0.015f : 0.007f) : (sleeping ? 0.005f : 0.0035f)) / 2.25f;

    public static float SpeedMultiplier(int endurance) => 1.3f * (1f + (Math.Clamp(endurance, 1, 20) - 10) * 0.005f);

    private int Endurance(EntityUid uid) => TryComp<RockhillCharacterStatsComponent>(uid, out var stats)
        ? stats.Endurance
        : 10;

    private void OnMapInit(EntityUid uid, RockhillSprintComponent comp, MapInitEvent args)
    {
        comp.Current = Capacity(Endurance(uid), comp.Athletics);
        comp.Energy = EnergyCapacity(Endurance(uid), comp.Athletics);
        _actions.AddAction(uid, ref comp.Action, "ActionRockhillSprint");
        UpdateResourceState(uid, comp);
    }

    private void OnSprint(EntityUid uid, RockhillSprintComponent comp, RockhillSprintActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (!comp.Active && (comp.Energy <= 0f || comp.Current <= 0f || HasComp<SleepingComponent>(uid)))
        {
            _popup.PopupEntity(Loc.GetString("rockhill-sprint-too-tired"), uid, uid);
            return;
        }

        SetActive(uid, comp, !comp.Active);
    }

    public void Disable(EntityUid uid)
    {
        if (TryComp<RockhillSprintComponent>(uid, out var comp) && comp.Active)
            SetActive(uid, comp, false);
    }

    private void SetActive(EntityUid uid, RockhillSprintComponent comp, bool active)
    {
        comp.Active = active;
        if (active)
            EntityManager.System<RockhillSneakSystem>().Disable(uid);
        _actions.SetToggled(comp.Action, active);
        _movement.RefreshMovementSpeedModifiers(uid);
    }

    private void OnRefresh(EntityUid uid, RockhillSprintComponent comp, RefreshMovementSpeedModifiersEvent args)
    {
        if (comp.Active)
            args.ModifySpeed(1f, SpeedMultiplier(Endurance(uid)));
    }

    /// <summary>Spends short-term stamina and bills the same amount to long-term energy.</summary>
    public bool TrySpendStamina(EntityUid uid, float amount)
    {
        if (!float.IsFinite(amount) || amount <= 0f ||
            !TryComp<RockhillSprintComponent>(uid, out var comp) || amount > comp.Current)
            return false;

        comp.Current -= amount;
        comp.Energy = Math.Max(0f, comp.Energy - amount);
        comp.RecoveryRemaining = comp.RecoveryDelay;
        if (comp.Active && (comp.Current <= 0f || comp.Energy <= 0f))
            SetActive(uid, comp, false);
        UpdateResourceState(uid, comp);
        return true;
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<RockhillSprintComponent, InputMoverComponent, PhysicsComponent>();
        while (query.MoveNext(out var uid, out var comp, out var input, out var physics))
        {
            var sleeping = HasComp<SleepingComponent>(uid);
            var inBed = TryComp<BuckleComponent>(uid, out var buckle) && HasComp<HealOnBuckleComponent>(buckle.BuckledTo);
            var resting = sleeping || inBed || (_standing.IsDown(uid) && !input.HasDirectionalMovement);
            var distance = 0f;
            if (!resting && comp.Active && input.Sprinting && input.HasDirectionalMovement && input.CanMove &&
                physics.BodyStatus == BodyStatus.OnGround && physics.LinearVelocity.LengthSquared() > 0.04f &&
                !_gravity.IsWeightless(uid) && !(TryComp<ClimbingComponent>(uid, out var climbing) && climbing.IsClimbing))
            {
                // SS14 movement is continuous. Measure local-grid motion and apply the BYOND cost per tile.
                distance = physics.LinearVelocity.Length() * frameTime;
            }

            AdvanceResources(uid, comp, frameTime, distance, resting, sleeping, inBed);
        }
    }

    public void AdvanceResources(EntityUid uid, RockhillSprintComponent comp, float frameTime, float sprintDistance,
        bool resting = false, bool sleeping = false, bool inBed = false)
    {
        var endurance = Endurance(uid);
        var maxEnergy = EnergyCapacity(endurance, comp.Athletics);
        var maxStamina = Capacity(endurance, comp.Athletics);
        comp.Energy = Math.Min(maxEnergy, comp.Energy);
        comp.Current = Math.Min(maxStamina, comp.Current);

        if (resting)
        {
            if (comp.Active)
                SetActive(uid, comp, false);

            comp.Energy = Math.Min(maxEnergy, comp.Energy + maxEnergy * RestRecoveryFraction(sleeping, inBed) * frameTime);
        }

        if (!resting && comp.Active && sprintDistance > 0f)
        {
            var cost = Math.Min(sprintDistance * comp.SprintCostPerTile, Math.Min(comp.Current, comp.Energy));
            if (cost > 0f)
                TrySpendStamina(uid, cost);
            else
                SetActive(uid, comp, false);

            if (!comp.Active)
                _popup.PopupEntity(Loc.GetString("rockhill-sprint-exhausted"), uid, uid);

            return;
        }

        var recoveryTime = Math.Max(0f, frameTime - comp.RecoveryRemaining);
        comp.RecoveryRemaining = Math.Max(0f, comp.RecoveryRemaining - frameTime);
        if (recoveryTime > 0f)
            comp.Current = Math.Min(maxStamina, comp.Current + comp.RecoveryPerSecond *
                RecoveryMultiplier(comp.Energy, maxEnergy) * recoveryTime);
        UpdateResourceState(uid, comp);
    }

    private void UpdateResourceState(EntityUid uid, RockhillSprintComponent comp)
    {
        if (!TryComp<RockhillCharacterStatsComponent>(uid, out var stats))
            return;

        var stamina = (int) Math.Ceiling(comp.Current);
        var maxStamina = (int) Capacity(stats.Endurance, comp.Athletics);
        var energy = (int) Math.Ceiling(comp.Energy);
        var maxEnergy = (int) EnergyCapacity(stats.Endurance, comp.Athletics);
        if (stats.Stamina == stamina && stats.MaxStamina == maxStamina && stats.Energy == energy && stats.MaxEnergy == maxEnergy)
            return;

        stats.Stamina = stamina;
        stats.MaxStamina = maxStamina;
        stats.Energy = energy;
        stats.MaxEnergy = maxEnergy;
        Dirty(uid, stats);
    }
}
