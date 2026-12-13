using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.EntityEffects.Effects;

/// <summary>
/// Raises an event on the target entity or the user.
/// </summary>
/// <remarks>
/// The event is raised by-ref.
/// </remarks>
public sealed partial class RaiseEventEntityEffectSystem : EntityEffectSystem<MetaDataComponent, RaiseEvent>
{
    protected override void Effect(Entity<MetaDataComponent> entity, ref EntityEffectEvent<RaiseEvent> args)
    {
        DebugTools.Assert(args.Effect.Event != null); // Did someone put null in here or what?
        RaiseLocalEvent(entity.Owner, ref args.Effect.Event, args.Effect.Broadcast);
    }
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class RaiseEvent : EntityEffectBase<RaiseEvent>
{
    [DataField(required: true)]
    public object? Event;

    [DataField]
    public bool Broadcast;

    [DataField]
    public LocId? Description;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Description != null ? Loc.GetString(Description.Value) : null;
    }
}
