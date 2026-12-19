using Content.Shared.Damage.Components;

namespace Content.Shared.Damage.Systems;

/// <summary>
/// Flag which represents which damage model and entity is using.
/// Multiple damage models may be present at the same time.
/// </summary>
[Flags]
public enum DamageModel
{
    /// <summary>
    /// The entity is not capable of taking damage.
    /// </summary>
    None = 0,
    /// <summary>
    /// This entity uses the <see cref="InjurableSystem"/> damage model
    /// and has the <see cref="InjurableComponent"/>.
    /// </summary>
    Injurable = 1 << 0,
    All = Injurable,
}
