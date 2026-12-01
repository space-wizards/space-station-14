using System.Linq;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Clothing.Components;
using Content.Shared.Contraband;
using Content.Shared.Emp;
using Content.Shared.IdentityManagement;
using Content.Shared.IdentityManagement.Components;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item;
using Content.Shared.Lock;
using Content.Shared.Tag;
using Content.Shared.Verbs;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared.Clothing.EntitySystems;

public abstract partial class SharedChameleonClothingSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private ClothingSystem _clothingSystem = default!;
    [Dependency] private ContrabandSystem _contraband = default!;
    [Dependency] private IdentitySystem _identity = default!;
    [Dependency] private SharedItemSystem _itemSystem = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private LockSystem _lock = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private INetManager _net = default!;

    private static readonly SlotFlags[] IgnoredSlots =
    {
        SlotFlags.NONE,
        SlotFlags.All,
        SlotFlags.PREVENTEQUIP,
    };

    private static readonly SlotFlags NotClothingSlots = SlotFlags.PREVENTEQUIP & SlotFlags.SUITSTORAGE;

    private static readonly SlotFlags[] Slots = Enum.GetValues<SlotFlags>().Except(IgnoredSlots).ToArray();

    private readonly Dictionary<SlotFlags, List<EntProtoId>> _data = new();

    public readonly Dictionary<SlotFlags, List<string>> ValidVariants = new();

    private static readonly ProtoId<TagPrototype> WhitelistChameleonTag = "WhitelistChameleon";

    public override void Initialize()
    {
        base.Initialize();

        PrepareAllVariants();
    }

    #region Events

    [SubscribeLocalEvent]
    private void OnPrototypeReload(EntityUid uid, ChameleonClothingComponent component, ref PrototypesReloadedEventArgs args)
    {
        PrepareAllVariants();
    }

    [SubscribeLocalEvent]
    private void OnMapInit(EntityUid uid, ChameleonClothingComponent component, MapInitEvent args)
    {
        if (component.InitialiseList != null)
            component.CopyTarget = _random.Pick(component.InitialiseList);

        if (component.CopyTarget == null)
            component.CopyTarget = MetaData(uid).EntityPrototype?.ID;

        SetSelectedPrototype(uid, component.CopyTarget, true, component: component);
    }

    [SubscribeLocalEvent]
    private void OnSelected(EntityUid uid, ChameleonClothingComponent component, ChameleonPrototypeSelectedMessage args)
    {
        SetSelectedPrototype(uid, args.SelectedId, component: component);
    }

    [SubscribeLocalEvent]
    private void OnGotEquipped(EntityUid uid, ChameleonClothingComponent component, ref GotEquippedEvent args)
    {
        if (_timing.ApplyingState)
            return; // Already networked as part of the same gamestate

        component.User = args.EquipTarget;
        Dirty(uid, component);
    }

    [SubscribeLocalEvent]
    private void OnGotUnequipped(EntityUid uid, ChameleonClothingComponent component, ref GotUnequippedEvent args)
    {
        if (_timing.ApplyingState)
            return; // Already networked as part of the same gamestate

        component.User = null;
        Dirty(uid, component);
    }

    [SubscribeLocalEvent]
    private void OnVerb(Entity<ChameleonClothingComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || _lock.IsLocked(ent.Owner))
            return;

        if (!ent.Comp.ShowVerb)
            return;

        // Can't pass args from a ref event inside of lambdas
        var user = args.User;

        args.Verbs.Add(new InteractionVerb()
        {
            Text = Loc.GetString("chameleon-component-verb-text"),
            Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/settings.svg.192dpi.png")),
            Act = () => _ui.TryToggleUi(ent.Owner, ChameleonUiKey.Key, user)
        });
    }

    [SubscribeLocalEvent]
    private void OnEmpPulse(EntityUid uid, ChameleonClothingComponent component, ref EmpPulseEvent args)
    {
        if (!component.AffectedByEmp)
            return;

        if (component.EmpContinuous)
            component.NextEmpChange = _timing.CurTime + TimeSpan.FromSeconds(1f / component.EmpChangeIntensity);

        if (_net.IsServer) // needs RandomPredicted
        {
            var pick = GetRandomValidPrototype(component.Slot, component.RequireTag);
            SetSelectedPrototype(uid, pick, component: component);
        }

        args.Affected = true;
        args.Disabled = true;
    }

    #endregion
    #region Proto Changing

    /// <summary>
    /// Update the original and current access, retaining access that the entity began with.
    /// </summary>
    protected void UpdateAccess(EntityUid uid, EntityPrototype proto)
    {
        if (!TryComp(uid, out AccessReaderComponent? accessUid) || !proto.TryComp(out AccessReaderComponent? accessProto, Factory))
            return;

        var test = accessUid;
        var accesses = _access.CompareNewAccess(test); //gets the difference between the "original" and "current" which should be whatever the intial access is
        if (accesses.Count <= 0) //if there is no difference, there has been no chameleoning or there is no other access attached to the current proto so we just take the current initial access list
        {
            accesses = accessUid.AccessLists; //this also results in any changes to access from an access config being copied over which is also fine.
            Dirty(uid, accessUid);
        }
        _access.ReplaceOriginalAccess((uid, accessUid), accessProto.AccessLists); //remove the original proto accesses and replace with the new
        _access.TrySetAccesses((uid, accessUid), accessProto.AccessLists.Concat(accesses).ToList()); //Add new proto access along with original access this entity began with
    }

    /// <summary>
    /// Resize the chameleon item to match that of what it is copying
    /// </summary>
    protected void UpdateSize(EntityUid uid, EntityPrototype proto)
    {
        if (!TryComp(uid, out ItemComponent? itemComp))
            return;

        if (!proto.TryComp(out ItemComponent? itemProto, Factory))
        {
            _itemSystem.SetSize(uid, "Colossal", itemComp); //if target is not an item, make it colossal. No 1x1 nuclear devices.
            _itemSystem.SetShape(uid, null, itemComp);
            return;
        }

        _itemSystem.SetSize(uid, itemProto.Size, itemComp);
        _itemSystem.SetShape(uid, itemProto.Shape, itemComp);
    }
    private void UpdateUi(EntityUid uid, ChameleonClothingComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        var state = new ChameleonBoundUserInterfaceState(component.Slot, component.CopyTarget, component.RequireTag);
        _ui.SetUiState(uid, ChameleonUiKey.Key, state);
    }

    // Updates chameleon visuals and meta information.
    // This function is called on a server after user selected new outfit.
    // And after that on a client after state was updated.
    // This 100% makes sure that server and client have exactly same data.
    protected void UpdateVisuals(EntityUid uid, ChameleonClothingComponent component)
    {
        if (string.IsNullOrEmpty(component.CopyTarget) ||
            !ProtoMan.Resolve(component.CopyTarget, out EntityPrototype? proto))
            return;

        // copy name and description, unless its an ID card
        if (!HasComp<IdCardComponent>(uid))
        {
            var meta = MetaData(uid);
            _metaData.SetEntityName(uid, proto.Name, meta);
            _metaData.SetEntityDescription(uid, proto.Description, meta);
        }

        // item sprite logic
        if (TryComp(uid, out ItemComponent? item) &&
            proto.TryComp(out ItemComponent? otherItem, Factory))
        {
            _itemSystem.CopyVisuals(uid, otherItem, item);
        }

        // clothing sprite logic
        if (TryComp(uid, out ClothingComponent? clothing) &&
            proto.TryComp(out ClothingComponent? otherClothing, Factory))
        {
            _clothingSystem.CopyVisuals(uid, otherClothing, clothing);
        }

        // appearance data logic
        if (TryComp(uid, out AppearanceComponent? appearance) &&
            proto.TryComp(out AppearanceComponent? appearanceOther, Factory))
        {
            _appearance.AppendData(appearanceOther, uid);
            Dirty(uid, appearance);
        }

        // world sprite icon, this happens last as item sprite locations can be linked to the base sprite
        // if this changes first, false errors can occur when an item is changed in hand between something that doesn't have inhand sprites and something that does.
        UpdateSprite(uid, proto);

        // properly mark contraband
        if (proto.TryComp(out ContrabandComponent? contra, Factory))
        {
            EnsureComp<ContrabandComponent>(uid, out var current);
            _contraband.CopyDetails(uid, contra, current);
        }
        else
        {
            RemComp<ContrabandComponent>(uid);
        }
    }

    private void UpdateIdentityBlocker(EntityUid uid, ChameleonClothingComponent component, EntityPrototype proto)
    {
        if (proto.HasComp<IdentityBlockerComponent>(Factory))
            EnsureComp<IdentityBlockerComponent>(uid);
        else
            RemComp<IdentityBlockerComponent>(uid);

        if (component.User != null)
            _identity.QueueIdentityUpdate(component.User.Value);
    }

    protected virtual void UpdateSprite(EntityUid uid, EntityPrototype proto) { }

    /// <summary>
    ///
    /// </summary>
    public void SetSelectedPrototype(EntityUid uid, string? protoId, bool forceUpdate = false, bool validate = true,
        ChameleonClothingComponent? component = null)
    {
        if (!Resolve(uid, ref component, false))
            return;

        // check that wasn't already selected
        // forceUpdate on component init ignores this check
        if (component.CopyTarget == protoId && !forceUpdate)
            return;

        // make sure that it is valid change
        if (string.IsNullOrEmpty(protoId) || !ProtoMan.TryIndex(protoId, out EntityPrototype? proto))
            return;

        if (validate)
        {
            var valid = false;
            foreach (var flag in Enum.GetValues<SlotFlags>()) //validation assumes a single flag, so check one at a time
            {
                if (!component.Slot.HasFlag(flag) || flag == SlotFlags.NONE)
                    continue;

                if (IsValidTarget(proto, flag, component.RequireTag, !flag.HasFlag(NotClothingSlots)))
                    valid = true;
            }
            if (valid == false)
                return;
        }

        component.CopyTarget = protoId;
        if (component.CopyAccessReader == true)
            UpdateAccess(uid, proto);
        if (component.CopySize == true)
            UpdateSize(uid, proto);
        UpdateIdentityBlocker(uid, component, proto);
        UpdateVisuals(uid, component);
        UpdateUi(uid, component);
        Dirty(uid, component);
    }

    #endregion
    #region Proto Validation

    /// <summary>
    ///     Check if this entity prototype is valid target for chameleon item.
    /// </summary>
    public bool IsValidTarget(EntityPrototype proto, SlotFlags chameleonSlot = SlotFlags.NONE, string? requiredTag = null, bool? isClothing = null)
    {
        // check if entity is valid
        if (proto.Abstract || proto.HideSpawnMenu)
            return false;

        // check if it is marked as valid chameleon target
        proto.TryComp(out TagComponent? tag, Factory);
        proto.TryComp(out WhitelistChameleonComponent? whitelist, Factory);

        if (!(tag != null && _tag.HasTag(tag, WhitelistChameleonTag) || whitelist != null && whitelist.Valid))
            return false;

        if (requiredTag != null && !(tag != null && _tag.HasTag(tag, requiredTag) || whitelist != null && whitelist.Tags.Contains(requiredTag)))
            return false;

        proto.TryComp(out ClothingComponent? clothing, Factory);

        // if limiting to only clothing, do not allow non clothing or clothing without slots or clothing that does not match the assigned slot
        if (isClothing == true && (clothing == null || clothing.Slots == SlotFlags.NONE || !clothing.Slots.HasFlag(chameleonSlot)))
            return false;

        // if not allowing clothing but item has clothing component, check to make sure its SlotFlag is only NONE or has SUITSTORAGE (EG: weapons which can be worn on the back)
        if (isClothing == false && clothing != null && !clothing.Slots.HasFlag(chameleonSlot))
            return false;

        return true;
    }

    /// <summary>
    ///     Get a list of valid chameleon targets for these slots.
    /// </summary>
    public IEnumerable<EntProtoId> GetValidTargets(SlotFlags slot, string? tag = null)
    {
        var validTargets = new List<EntProtoId>();
        foreach (var flag in Enum.GetValues<SlotFlags>()) //_data[flag] assume a single SlotFlag, so check for each provided SlotFlag
        {
            if (!slot.HasFlag(flag) || flag == SlotFlags.NONE)
                continue;

            if (tag != null)
            {
                foreach (var proto in _data[flag])
                {
                    if (IsValidTarget(ProtoMan.Index(proto), flag, tag, !flag.HasFlag(NotClothingSlots)) && !validTargets.Contains(proto))
                        validTargets.Add(proto);
                }
            }
            else
            {
                foreach (var proto in _data[flag])
                {
                    if (!validTargets.Contains(proto))
                        validTargets.Add(proto);
                }

            }
        }

        return validTargets;
    }

    /// <summary>
    ///     Get a random prototype for a given slot.
    /// </summary>
    public string GetRandomValidPrototype(SlotFlags slot, string? tag = null)
    {
        return _random.Pick(GetValidTargets(slot, tag).ToList());
    }

    protected void PrepareAllVariants()
    {
        _data.Clear();
        var prototypes = ProtoMan.EnumeratePrototypes<EntityPrototype>();

        foreach (var proto in prototypes)
        {
            // check if this is valid clothing
            if (!IsValidTarget(proto))
                continue;
            if (proto.TryComp(out ClothingComponent? item, Factory))
            {
                // sort item by their slot flags
                // one item can be placed in several buckets
                foreach (var slot in Slots)
                {
                    if (!item.Slots.HasFlag(slot))
                        continue;

                    if (!_data.ContainsKey(slot))
                    {
                        _data.Add(slot, new List<EntProtoId>());
                    }
                    _data[slot].Add(proto.ID);
                }
            }
            else
            {   // WhitelistChameleon tagged entities that are not clothing go into the PREVENTEQUIP SlotFlag, additional tags will be needed to seperate them further.
                if (!_data.ContainsKey(SlotFlags.PREVENTEQUIP))
                {
                    _data.Add(SlotFlags.PREVENTEQUIP, new List<EntProtoId>());
                }
                _data[SlotFlags.PREVENTEQUIP].Add(proto.ID);
            }
        }
    }
    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        // Randomize EMP-affected clothing
        var query = EntityQueryEnumerator<EmpDisabledComponent, ChameleonClothingComponent>();
        while (query.MoveNext(out var uid, out _, out var chameleon))
        {
            if (!chameleon.EmpContinuous)
                continue;

            if (_timing.CurTime < chameleon.NextEmpChange)
                continue;

            // randomly pick cloth element from available and apply it
            var pick = GetRandomValidPrototype(chameleon.Slot, chameleon.RequireTag);
            SetSelectedPrototype(uid, pick, component: chameleon);

            chameleon.NextEmpChange += TimeSpan.FromSeconds(1f / chameleon.EmpChangeIntensity);
        }
    }
}
# endregion
