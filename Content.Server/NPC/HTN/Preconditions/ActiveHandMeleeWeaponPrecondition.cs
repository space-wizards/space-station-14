using Content.Shared.Hands.EntitySystems;
using Content.Shared.Weapons.Melee;

namespace Content.Server.NPC.HTN.Preconditions;

/// <summary>
/// Returns true if the active hand holds a melee weapon that can actually deal damage.
/// Items that only have a <see cref="MeleeWeaponComponent"/> so they can be thrown, such as
/// drink containers, count as not being a usable weapon.
/// When inverted, returns true if the active hand is empty or holds something that is not
/// a damaging melee weapon.
/// </summary>
public sealed partial class ActiveHandMeleeWeaponPrecondition : HTNPrecondition
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private SharedHandsSystem _handsSystem = default!;

    [DataField]
    public bool Invert;

    public override bool IsMet(NPCBlackboard blackboard)
    {
        if (!blackboard.TryGetValue<EntityUid>(NPCBlackboard.Owner, out var owner, _entManager)
            || !blackboard.TryGetValue<string>(NPCBlackboard.ActiveHand, out var hand, _entManager))
        {
            return Invert;
        }

        var hasUsableWeapon = _handsSystem.TryGetHeldItem(owner, hand, out var entity)
                              && _entManager.TryGetComponent<MeleeWeaponComponent>(entity, out var melee)
                              && melee.Damage.GetTotal() > 0;

        return Invert ? !hasUsableWeapon : hasUsableWeapon;
    }
}
