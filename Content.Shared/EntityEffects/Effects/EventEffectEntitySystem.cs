using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.EntityEffects.Effects;

/// <summary>
/// Raises an event on the target entity or the user.
/// </summary>
/// <remarks>
/// The event is raised by-ref.
/// </remarks>
public sealed partial class EventEffectEntitySystem : EntityEffectSystem<MetaDataComponent, EventEffect>
{
    protected override void Effect(Entity<MetaDataComponent> entity, ref EntityEffectEvent<EventEffect> args)
    {
        DebugTools.Assert(args.Effect.Event != null); // Did someone put null in here or what?
        switch (args.Effect.Type)
        {
            case EventType.Directed:
                RaiseLocalEvent(entity.Owner, ref args.Effect.Event);
                break;
            case EventType.Broadcast:
                RaiseLocalEvent(ref args.Effect.Event);
                break;
            case EventType.All:
                RaiseLocalEvent(entity.Owner, ref args.Effect.Event, true);
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class EventEffect : EntityEffectBase<EventEffect>
{
    [DataField(required: true)]
    public object? Event;

    [DataField]
    public EventType Type;

    [DataField]
    public LocId? Description;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Description != null ? Loc.GetString(Description.Value) : null;
    }
}

public enum EventType
{
    Directed,
    Broadcast,
    All,
}
