using Robust.Shared.Configuration;
using Robust.Shared.Serialization;

namespace Content.Shared.Rockhill;

[CVarDefs]
public sealed class RockhillMovementCVars
{
    public static readonly CVarDef<bool> HoldSprint = CVarDef.Create("rockhill.hold_sprint", false, CVar.CLIENTONLY | CVar.ARCHIVE);
    public static readonly CVarDef<bool> HoldSneak = CVarDef.Create("rockhill.hold_sneak", false, CVar.CLIENTONLY | CVar.ARCHIVE);
}

// Use an explicit state, not a toggle: stamina loss or a rejected press cannot invert the release.
[Serializable, NetSerializable]
public sealed class RockhillHoldMovementEvent(NetEntity actor, bool sprint, bool pressed) : EntityEventArgs
{
    public readonly NetEntity Actor = actor;
    public readonly bool Sprint = sprint;
    public readonly bool Pressed = pressed;
}
