using Robust.Shared.GameStates;

namespace Content.Shared.StickyItem;

/// <summary>
/// This component indicates that an entity ignores the <see cref="StickyItemStatusEffectComponent"/> on items.
/// </summary>
/// <remarks>Careful adding this to player content! It has strong design implications!</remarks>
[RegisterComponent, NetworkedComponent]
[Access(typeof(StickyItemStatusEffectSystem))]
public sealed partial class GluedImmuneComponent : Component;
