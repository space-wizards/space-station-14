using Robust.Shared.Serialization;

namespace Content.Shared.Light;

/// <summary>
/// Raised when a player presses the flashlight keybind.
/// </summary>
[Serializable, NetSerializable]
public sealed class ToggleFlashlightEvent(NetEntity flashlight) : EntityEventArgs
{
    public NetEntity Flashlight = flashlight;
}
