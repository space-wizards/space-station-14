using Content.Client.PDA;
using Content.Shared.Chameleon.Components;
using Content.Shared.Chameleon.Systems;
using Robust.Client.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Map;

namespace Content.Client.Chameleon.Systems;

// All valid items for chameleon are calculated on client startup and stored in dictionary.
public sealed partial class ClientChameleonItemSystem : SharedChameleonItemSystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private AppearanceSystem _appearance = default!;
    public override void Initialize()
    {
        base.Initialize();

        PrepareAllVariants();
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnProtoReloaded);
    }

    private void OnProtoReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<EntityPrototype>())
            PrepareAllVariants();
    }

    [SubscribeLocalEvent]
    private void HandleState(Entity<ChameleonItemComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateVisuals(ent);
    }

    protected override void UpdateSprite(EntityUid uid, EntityPrototype proto)
    {
        base.UpdateSprite(uid, proto);
        if (TryComp(uid, out SpriteComponent? sprite)
            && proto.TryComp(out SpriteComponent? otherSprite, Factory))
        {
            // TODO no system method to replace this with.
            // otherSprite.Owner is Invalid here because the component is being taken from a prototype.
            // This is very fragile because if resolves ever start checking if an entity is invalid this will throw
            // even though this ends up calling the system, its better to leave this warning here until theres a proper method
            sprite.CopyFrom(otherSprite);
        }

        // Edgecase for PDAs to include visuals when UI is open
        if (TryComp(uid, out PdaBorderColorComponent? borderColor)
            && proto.TryComp(out PdaBorderColorComponent? otherBorderColor, Factory))
        {
            borderColor.BorderColor = otherBorderColor.BorderColor;
            borderColor.AccentHColor = otherBorderColor.AccentHColor;
            borderColor.AccentVColor = otherBorderColor.AccentVColor;
        }
    }

    protected override void UpdateSpriteEnt(EntityUid uid, EntityUid copy)
    {
        //if (copy == null)
        //    return;

        //var copyEnt = Spawn(copy, MapCoordinates.Nullspace); //create temporary entity to get the sprite of
        /*if (TryComp(copyEnt, out AppearanceComponent? copyApp))
            _appearance.QueueUpdate(copyEnt, copyApp); //ensure we are updated

        if (TryComp(uid, out SpriteComponent? spriteComp)
            && TryComp(copyEnt, out SpriteComponent? copyComp))
        {
            _appearance.OnChangeData(copyEnt, copyComp); //ensure we are updated
            _sprite.CopySprite((copyEnt, copyComp), (uid, spriteComp));
            if (TryComp(uid, out AppearanceComponent? appearance))
                _appearance.QueueUpdate(uid, appearance); //ensure we are updated
        }
        if (TryComp(copyEnt, out GenericVisualizerComponent? visComp))
        {
            CopyComp(copyEnt, uid, visComp);
        }
        QueueDel(copyEnt);*/

        if (TryComp(uid, out SpriteComponent? spriteComp)
            && TryComp(copy, out SpriteComponent? copyComp))
        {
            _sprite.CopySprite((copy, copyComp), (uid, spriteComp));
        }
        if (TryComp(uid, out AppearanceComponent? appearance))
            _appearance.QueueUpdate(uid, appearance); //ensure we are updated
    }
}
