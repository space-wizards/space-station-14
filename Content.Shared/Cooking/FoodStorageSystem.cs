using Content.Shared.Construction.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Cooking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;

namespace Content.Shared.Cooking;

public sealed partial class FoodStorageSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    
    public override void Initialize()
    {
        base.Initialize();
        
        SubscribeLocalEvent<FoodStorageComponent, InteractUsingEvent>(OnInteractUsing, after: [typeof(AnchorableSystem)]);
    }
    
    // Do insert and OnInteractUsing are pretty much copied from SharedSmartFridgeSystem, should make a generic thingi instead 
    private bool DoInsert(Entity<FoodStorageComponent> ent, EntityUid user, IEnumerable<EntityUid> usedItems, bool playSound)
    {
        if (!_container.TryGetContainer(ent, ent.Comp.Container, out var container))
            return false;

        bool anyInserted = false;
        foreach (var used in usedItems)
        {
            if (!_whitelist.CheckBoth(used, ent.Comp.Blacklist, ent.Comp.Whitelist))
                continue;
            anyInserted = true;

            _container.Insert(used, container);
        }

        if (anyInserted && playSound)
        {
            _audio.PlayPredicted(ent.Comp.InsertSound, ent, user);
        }

        return anyInserted;
    }

    private void OnInteractUsing(Entity<FoodStorageComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !_hands.CanDrop(args.User, args.Used))
            return;

        args.Handled = DoInsert(ent, args.User, [args.Used], true);
    }
}
