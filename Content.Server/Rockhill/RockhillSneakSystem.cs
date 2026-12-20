using Content.Server.Stealth;
using Content.Shared.Actions;
using Content.Shared.Bed.Sleep;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Rockhill;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Light;
using Robust.Shared.Timing;

namespace Content.Server.Rockhill;

public sealed class RockhillSneakSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly IConfigurationManager _config = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly LightLevelSystem _lights = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly ServerStealthSystem _stealth = default!;

    private static readonly TimeSpan SampleInterval = TimeSpan.FromSeconds(0.25);
    private static readonly TimeSpan AttackReveal = TimeSpan.FromSeconds(6);
    private bool HasLights => _config.GetCVar(CVars.LookupEnableServerLightTree);

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RockhillSneakComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<RockhillSneakComponent, RockhillSneakActionEvent>(OnSneak);
        SubscribeLocalEvent<RockhillSneakComponent, RefreshMovementSpeedModifiersEvent>(OnRefresh);
        SubscribeLocalEvent<RockhillSneakComponent, MeleeAttackEvent>(OnMelee);
        SubscribeLocalEvent<RockhillSneakComponent, SelfBeforeGunShotEvent>(OnShot);
    }

    public static bool ShouldHide(float illumination, int sneakSkill, bool wasHidden) =>
        illumination <= RockhillSneakTuning.LightThreshold(sneakSkill, wasHidden);

    private void OnMapInit(EntityUid uid, RockhillSneakComponent comp, MapInitEvent args)
    {
        EnsureComp<RockhillConcealmentComponent>(uid);
        _actions.AddAction(uid, ref comp.Action, "ActionRockhillSneak");
    }

    private void OnSneak(EntityUid uid, RockhillSneakComponent comp, RockhillSneakActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        SetActive(uid, comp, !comp.Active);
        if (!comp.Active)
            return;

        if (!HasLights || !_lights.TryCalculateLightLevel(uid, out var level))
        {
            _popup.PopupEntity(Loc.GetString("rockhill-sneak-no-light-check"), uid, uid);
            return;
        }

        var threshold = RockhillSneakTuning.LightThreshold(comp.Skill, comp.Hidden);
        Log.Debug($"Rockhill sneak at {ToPrettyString(uid)}: illumination {level:F2}, threshold {threshold:F2}, skill {comp.Skill}.");
        if (RockhillSneakTuning.OwnerOpacityPercent(level, comp.Skill) == 100)
        {
#if DEBUG
            // Report the exact sample in local Debug without asking the player to find obscure map coordinates.
            _popup.PopupEntity(Loc.GetString("rockhill-sneak-too-bright-debug",
                ("level", (int) MathF.Round(level * 100f)),
                ("threshold", 100)), uid, uid);
#else
            _popup.PopupEntity(Loc.GetString("rockhill-sneak-too-bright"), uid, uid);
#endif
        }
    }

    private void OnRefresh(EntityUid uid, RockhillSneakComponent comp, RefreshMovementSpeedModifiersEvent args)
    {
        if (comp.Active)
            args.ModifySpeed(0.85f, 0.55f);
    }

    private void OnMelee(EntityUid uid, RockhillSneakComponent comp, ref MeleeAttackEvent args) => Reveal(uid, comp);

    private void OnShot(EntityUid uid, RockhillSneakComponent comp, SelfBeforeGunShotEvent args) => Reveal(uid, comp);

    private void Reveal(EntityUid uid, RockhillSneakComponent comp)
    {
        comp.RevealUntil = _timing.CurTime + AttackReveal;
        SetHidden(uid, comp, false, attackReveal: true);
        SetOwnerOpacity(uid, comp.Skill, 100);
    }

    private void SetHidden(EntityUid uid, RockhillSneakComponent comp, bool hidden, bool attackReveal = false)
    {
        var marker = EnsureComp<RockhillConcealmentComponent>(uid);
        if (marker.Concealed != hidden || marker.Skill != comp.Skill || (attackReveal && !marker.AttackReveal))
        {
            marker.Concealed = hidden;
            marker.Skill = comp.Skill;
            marker.AttackReveal = attackReveal;
            marker.ChangedAt = _timing.CurTime;
            Dirty(uid, marker);
        }

        if (comp.Hidden == hidden)
            return;

        comp.Hidden = hidden;
        if (TryComp<RockhillCharacterStatsComponent>(uid, out var stats))
        {
            stats.SneakConcealed = hidden;
            Dirty(uid, stats);
        }

        if (comp.Action is {} action)
            _stealth.SetEnabled(action, hidden);
    }

    private void SetOwnerOpacity(EntityUid uid, int skill, byte opacity)
    {
        if (!TryComp<RockhillCharacterStatsComponent>(uid, out var stats) ||
            (stats.SneakOwnerOpacityPercent == opacity && stats.SneakSkill == skill))
            return;

        stats.SneakOwnerOpacityPercent = opacity;
        stats.SneakSkill = skill;
        Dirty(uid, stats);
    }

    public void Disable(EntityUid uid)
    {
        if (TryComp<RockhillSneakComponent>(uid, out var comp) && comp.Active)
            SetActive(uid, comp, false);
    }

    private void SetActive(EntityUid uid, RockhillSneakComponent comp, bool active)
    {
        comp.Active = active;
        comp.NextCheck = _timing.CurTime;
        _actions.SetToggled(comp.Action, active);
        if (active)
            EntityManager.System<RockhillSprintSystem>().Disable(uid);
        else
        {
            SetHidden(uid, comp, false);
            SetOwnerOpacity(uid, comp.Skill, 100);
        }

        _movement.RefreshMovementSpeedModifiers(uid);
    }

    public override void Update(float frameTime)
    {
        var lightingAvailable = HasLights;
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<RockhillSneakComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.Active || comp.NextCheck > now)
                continue;

            comp.NextCheck = now + SampleInterval;
            if (_mobState.IsDead(uid) || HasComp<SleepingComponent>(uid))
            {
                SetActive(uid, comp, false);
                continue;
            }

            var level = 1f;
            if (!lightingAvailable || now < comp.RevealUntil || !_lights.TryCalculateLightLevel(uid, out level))
                level = 1f;

            SetHidden(uid, comp, ShouldHide(level, comp.Skill, comp.Hidden));
            SetOwnerOpacity(uid, comp.Skill, RockhillSneakTuning.OwnerOpacityPercent(level, comp.Skill));
        }
    }
}
