using Content.Shared.NPC.Prototypes;
using Content.Server.Actions;
using Content.Server.Chat;
using Content.Server.Chat.Systems;
using Content.Server.Emoting.Systems;
using Content.Server.NPC.HTN;
using Content.Shared.Speech.EntitySystems;
using Content.Shared.Armor;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Systems;
using Content.Shared.Cloning.Events;
using Content.Shared.Chat;
using Content.Shared.Damage.Systems;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Revolutionary;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Zombies.Components;
using Content.Shared.Zombies.Systems;

namespace Content.Server.Zombies;

public sealed partial class ZombieSystem : SharedZombieSystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private AutoEmoteSystem _autoEmote = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EmoteOnDamageSystem _emoteOnDamage = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedRoleSystem _role = default!;

    [Dependency] private EntityQuery<NonSpreaderZombieComponent> _nonSpreaderQuery;

    public readonly ProtoId<NpcFactionPrototype> Faction = "Zombie";

    public const SlotFlags ProtectiveSlots =
        SlotFlags.FEET |
        SlotFlags.HEAD |
        SlotFlags.EYES |
        SlotFlags.GLOVES |
        SlotFlags.MASK |
        SlotFlags.NECK |
        SlotFlags.INNERCLOTHING |
        SlotFlags.OUTERCLOTHING;

    [SubscribeLocalEvent]
    private void OnIncurableApplied(Entity<IncurableZombieComponent> effect, ref StatusEffectAppliedEvent args)
    {
        _actions.AddAction(effect, ref effect.Comp.Action, effect.Comp.ZombifySelfActionPrototype);
        _actions.GrantContainedActions(args.Target, effect.Owner);
        _faction.AddFaction(args.Target, Faction);
    }

    [SubscribeLocalEvent]
    private void OnZombifyDeathMapInit(Entity<ZombifyOnDeathComponent> effect, ref MapInitEvent args)
    {
        if (!_statusEffectQuery.TryComp(effect, out var statusEffect)
            || statusEffect.AppliedTo is not { } infected
            || !_mobState.IsDead(infected))
            return;

        ZombifyEntity(infected);
    }

    [SubscribeLocalEvent]
    private void OnSleepAttempt(Entity<ZombieComponent> zombified, ref TryingToSleepEvent args)
    {
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnGetCharacterDeadIC(Entity<ZombieComponent> zombified, ref GetCharactedDeadIcEvent args)
    {
        args.Dead = true;
    }

    [SubscribeLocalEvent]
    private void OnGetCharacterUnrevivableIC(Entity<ZombieComponent> zombified, ref GetCharacterUnrevivableIcEvent args)
    {
        args.Unrevivable = true;
    }

    [SubscribeLocalEvent(before: [typeof(VocalSystem), typeof(BodyEmotesSystem)])]
    private void OnEmote(Entity<ZombieComponent> zombified, ref EmoteEvent args)
    {
        // always play zombie emote sounds and ignore others
        if (args.Handled)
            return;

        ProtoMan.Resolve(zombified.Comp.EmoteSoundsId, out var sounds);

        args.Handled = _chat.TryPlayEmoteSound(zombified, sounds, args.Emote);
    }

    [SubscribeLocalEvent(after: [typeof(HTNSystem)])]
    private void OnMobState(Entity<ZombieComponent> zombified, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Alive)
        {
            // Groaning when damaged
            EnsureComp<EmoteOnDamageComponent>(zombified);
            _emoteOnDamage.AddEmote(zombified, "Scream");

            // Random groaning
            EnsureComp<AutoEmoteComponent>(zombified);
            _autoEmote.AddEmote(zombified, "ZombieGroan");
        }
        else
        {
            // Stop groaning when damaged
            _emoteOnDamage.RemoveEmote(zombified, "Scream");

            // Stop random groaning
            _autoEmote.RemoveEmote(zombified, "ZombieGroan");
        }
    }

    private float GetZombieInfectionChance(EntityUid target, ZombieComponent zombieComponent)
    {
        var chance = zombieComponent.BaseZombieInfectionChance;

        var armorEv = new CoefficientQueryEvent(ProtectiveSlots);
        RaiseLocalEvent(target, armorEv);
        foreach (var resistanceEffectiveness in zombieComponent.ResistanceEffectiveness.DamageDict)
        {
            if (armorEv.DamageModifiers.Coefficients.TryGetValue(resistanceEffectiveness.Key, out var coefficient))
            {
                // Scale the coefficient by the resistance effectiveness, very descriptive I know
                // For example. With 30% slash resist (0.7 coeff), but only a 60% resistance effectiveness for slash,
                // you'll end up with 1 - (0.3 * 0.6) = 0.82 coefficient, or a 18% resistance
                var adjustedCoefficient = 1 - ((1 - coefficient) * resistanceEffectiveness.Value.Float());
                chance *= adjustedCoefficient;
            }
        }

        var zombificationResistanceEv = new ZombificationResistanceQueryEvent(ProtectiveSlots);
        RaiseLocalEvent(target, zombificationResistanceEv);
        chance *= zombificationResistanceEv.TotalCoefficient;

        return MathF.Max(chance, zombieComponent.MinZombieInfectionChance);
    }

    [SubscribeLocalEvent]
    private void OnMeleeHit(Entity<ZombieComponent> zombified, ref MeleeHitEvent args)
    {
        if (!args.IsHit)
            return;

        var cannotSpread = _nonSpreaderQuery.HasComp(args.User);

        foreach (var target in args.HitEntities)
        {
            if (args.User == target)
                continue;

            if (!MobStateQuery.TryComp(target, out var mobState))
                continue;

            if (!CanBeCured(target))
            {
                // Don't infect, don't deal damage, do not heal from bites, don't pass go!
                args.Handled = true;
                continue;
            }

            if (_mobState.IsAlive(target, mobState))
            {
                _damageable.TryChangeDamage(args.User, zombified.Comp.HealingOnBite, true, false);

                // If we cannot infect the living target, the zed will just heal itself.
                if (!CanBeInfected(target) || cannotSpread || !_random.Prob(GetZombieInfectionChance(target, zombified.Comp)))
                    continue;

                _statusEffects.TrySetStatusEffectDuration(target, InfectedStatusEffect);
            }
            else
            {
                if (IsImmune(target) || cannotSpread)
                    continue;

                // If the target is dead and can be infected, infect.
                ZombifyEntity(target);
                args.Handled = true;
            }
        }
    }

    /// <summary>
    ///     This is the function to call if you want to unzombify an entity.
    /// </summary>
    /// <param name="source">the entity having the ZombieComponent</param>
    /// <param name="target">the entity you want to unzombify (different from source in case of cloning, for example)</param>
    /// <param name="zombieComp"></param>
    /// <remarks>
    ///     this currently only restores the skin/eye color from before zombified + removes clumsy zombie status effect
    ///     TODO: completely rethink how zombies are done to allow reversal.
    ///     TODO: maybe move to ZombieSystem.Transform.cs?
    /// </remarks>
    public bool UnZombify(EntityUid source, EntityUid target, ZombieComponent? zombieComp)
    {
        if (!Resolve(source, ref zombieComp))
            return false;

        _visualBody.ApplyProfiles(target, zombieComp.BeforeZombifiedProfiles);
        _visualBody.ApplyMarkings(target, zombieComp.BeforeZombifiedMarkings);

        _bloodstream.ChangeBloodReagents(target, zombieComp.BeforeZombifiedBloodReagents);

        // Restore the blood refresh amount to what it was before zombification. They can't regain blood otherwise.
        _bloodstream.ChangeBloodRefreshAmount(target, zombieComp.BeforeZombifiedBloodRefresh);
        _bloodstream.ChangeBloodIncreaseEnabled(target, true);

        // no longer a zombie, no longer *that* clumsy
        _statusEffects.TryRemoveStatusEffect(target, ZombifiedStatusEffect);

        // Remove the tags that we added during Zombification
        _tag.RemoveTag(target, CannotSuicideTag);
        _tag.RemoveTag(target, InvalidForGlobalSpawnSpellTag);
        return true;
    }

    [SubscribeLocalEvent]
    private void OnZombieCloning(Entity<ZombieComponent> zombified, ref CloningEvent args)
    {
        UnZombify(zombified.Owner, args.CloneUid, zombified.Comp);
    }

    // Make sure players that enter a zombie (for example via a ghost role or the mind swap spell) count as an antagonist.
    [SubscribeLocalEvent]
    private void OnMindAdded(Entity<ZombieComponent> zombified, ref MindAddedMessage args)
    {
        if (!_role.MindHasRole<ZombieRoleComponent>(args.Mind))
            _role.MindAddRole(args.Mind, "MindRoleZombie", mind: args.Mind.Comp);
    }

    // Remove the role when getting cloned, getting gibbed and borged, or leaving the body via any other method.
    // We also need to make sure the zombie is a ghost role because zombies with minds do not get a ghostrolecomponent
    [SubscribeLocalEvent]
    private void OnMindRemoved(Entity<ZombieComponent> zombified, ref MindRemovedMessage args)
    {
        _role.MindRemoveRole<ZombieRoleComponent>((args.Mind.Owner,  args.Mind.Comp));
        MakeGhostRole(zombified.Owner);
    }

    [SubscribeLocalEvent]
    private void OnAttemptConvert(Entity<ZombieComponent> zombified, ref AttemptConvertRevolutionaryEvent args)
    {
        args.Cancelled = true;
    }

    /// <summary>
    /// Makes the target entity a zombie ghost role. Should only be fired when the entity does not have a mind.
    /// </summary>
    private void MakeGhostRole(EntityUid zombified)
    {
        //yet more hardcoding. Visit zombie.ftl for more information.
        var ghostRole = EnsureComp<GhostRoleComponent>(zombified);
        EnsureComp<GhostTakeoverAvailableComponent>(zombified);

        ghostRole.RoleName = Loc.GetString("zombie-generic");
        ghostRole.RoleDescription = Loc.GetString("zombie-role-desc");
        ghostRole.RoleRules = Loc.GetString("zombie-role-rules");
        ghostRole.MindRoles.Add(MindRoleZombie);
    }
}
