using Content.Shared.Actions;
using Content.Shared.EntityEffects.Context;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityEffects.Effects;

/// <summary>
/// Adds an action unless this entity already has one from the same prototype.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T, TEffect}"/>
public sealed partial class AddActionEntityEffectSystem : EntityEffectSystem<MetaDataComponent, AddAction>
{
    [Dependency] private SharedActionsSystem _actions = default!;

    protected override void Effect(Entity<MetaDataComponent> entity, ref EntityEffectEvent<AddAction> args)
    {
        var actionPrototype = args.Effect.Action;
        foreach (var action in _actions.GetActions(entity))
        {
            if (actionPrototype.Equals(MetaData(action).EntityPrototype?.ID))
                return;
        }

        var added = _actions.AddAction(entity, actionPrototype);

        if (added != null)
            args.Context.SetData(args.Effect.ActionOutKey, added.Value);
    }
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class AddAction : EntityEffectBase<AddAction>, IOutSequenceEntityEffect
{
    /// <summary>
    /// Action entity prototype to grant to this entity.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Action;

    /// <summary>
    /// Action key that outputs the added action.
    /// </summary>
    [DataField]
    public EntityEffectContextKey<EntityUid>? ActionOutKey;

    public IEntityEffectContextKey?[] OutKeys => [ActionOutKey];
}
