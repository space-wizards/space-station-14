using Content.Shared.Movement.Pulling.Systems;

namespace Content.Shared.Movement.Pulling.Components;

/// <summary>
/// Marker component that forces entity, to which effect is applied,
/// to be unable to move if they are getting pulled by other entity.
/// </summary>
[RegisterComponent]
[Access(typeof(BlockMovementWhenPulledStatusEffectSystem))]
public sealed partial class BlockMovementWhenPulledStatusEffectComponent : Component;
