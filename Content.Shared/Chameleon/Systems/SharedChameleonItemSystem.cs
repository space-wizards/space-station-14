using System.Linq;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.UserInterface;
using Content.Shared.Chameleon.Components;
using Content.Shared.Clothing.Components;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Contraband;
using Content.Shared.Emp;
using Content.Shared.IdentityManagement;
using Content.Shared.IdentityManagement.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item;
using Content.Shared.Lock;
using Content.Shared.Tag;
using Content.Shared.Verbs;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared.Chameleon.Systems;

public abstract partial class SharedChameleonItemSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ClothingSystem _clothingSystem = default!;
    [Dependency] private ContrabandSystem _contraband = default!;
    [Dependency] private IdentitySystem _identity = default!;
    [Dependency] private SharedItemSystem _itemSystem = default!;
    [Dependency] private LockSystem _lock = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private ISerializationManager _serMan = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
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
    private void OnPrototypeReload(Entity<ChameleonItemComponent> ent, ref PrototypesReloadedEventArgs args)
    {
        PrepareAllVariants();
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<ChameleonItemComponent> ent, ref MapInitEvent args)
    {
        if (TryComp<ChameleonItemInitialiseComponent>(ent, out var initialComp))
            ent.Comp.CopyTarget = _random.Pick(initialComp.InitialiseList);

        if (ent.Comp.CopyTarget == null)
            ent.Comp.CopyTarget = MetaData(ent).EntityPrototype?.ID;

        SetSelectedPrototype(ent, ent.Comp.CopyTarget, true);
    }

    [SubscribeLocalEvent]
    private void OnSelected(Entity<ChameleonItemComponent> ent, ref ChameleonPrototypeSelectedMessage args)
    {
        SetSelectedPrototype(ent, args.SelectedId);
    }

    [SubscribeLocalEvent]
    private void OnGotEquipped(Entity<ChameleonItemComponent> ent, ref GotEquippedEvent args)
    {
        if (Timing.ApplyingState)
            return; // Already networked as part of the same gamestate

        ent.Comp.User = args.EquipTarget;
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnGotUnequipped(Entity<ChameleonItemComponent> ent, ref GotUnequippedEvent args)
    {
        if (Timing.ApplyingState)
            return; // Already networked as part of the same gamestate

        ent.Comp.User = null;
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnVerb(Entity<ChameleonItemComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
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
    private void OnEmpPulse(Entity<ChameleonItemEMPComponent> ent, ref EmpPulseEvent args)
    {
        if (!ent.Comp.AffectedByEmp || !TryComp(ent, out ChameleonItemComponent? chameleonComp))
            return;

        if (ent.Comp.EmpContinuous)
            ent.Comp.NextEmpChange = Timing.CurTime + TimeSpan.FromSeconds(1f / ent.Comp.EmpChangeIntensity);

        if (_net.IsServer) // needs RandomPredicted
        {
            var pick = GetRandomValidPrototype(chameleonComp.Slot, chameleonComp.Whitelist);
            SetSelectedPrototype((ent.Owner, chameleonComp), pick);
        }

        args.Affected = true;
        args.Disabled = true;
    }

    [SubscribeLocalEvent(before: [typeof(ActivatableUISystem)])] //For turning back into paper before reading it
    private void OnUseInHand(Entity<ChameleonItemResetComponent> ent, ref UseInHandEvent args)
    {
        if (!TryComp(ent, out ChameleonItemComponent? chameleonComp) || ent.Comp.ResetTarget == chameleonComp.CopyTarget)
            return;

        _audio.PlayPredicted(ent.Comp.Sound, ent, args.User);

        SetSelectedPrototype((ent.Owner, chameleonComp), ent.Comp.ResetTarget, false, false);
    }

    [SubscribeLocalEvent(before: [typeof(ActivatableUISystem)])] //For turning back into paper before reading it
    private void OnActivate(Entity<ChameleonItemResetComponent> ent, ref ActivateInWorldEvent args)
    {
        if (!args.Complex) // no mice fooling with the origami
            return;

        if (!TryComp(ent, out ChameleonItemComponent? chameleonComp) || ent.Comp.ResetTarget == chameleonComp.CopyTarget)
            return;

        _audio.PlayPredicted(ent.Comp.Sound, ent, args.User);

        SetSelectedPrototype((ent.Owner, chameleonComp), ent.Comp.ResetTarget, false, false);
    }

    #endregion
    #region Proto Changing

    /// <summary>
    /// Update the original and current access, retaining access that the entity began with.
    /// </summary>
    protected void UpdateAccess(EntityUid uid, EntityPrototype proto, ChameleonItemAccessReaderComponent comp)
    {
        if (comp.OneTime == true && comp.Copied == true)
            return;

        if (!TryComp(uid, out AccessReaderComponent? accessUid) || !proto.TryComp(out AccessReaderComponent? accessProto, Factory))
            return;

        var newAccess = accessProto.AccessLists;
        if (comp.RetainedAccess != null)
            newAccess = accessProto.AccessLists.Concat(comp.RetainedAccess).ToList();

        _access.SetOriginalAccesses((uid, accessUid), accessProto.AccessLists); //remove the original proto accesses and replace with the new
        _access.TrySetAccesses((uid, accessUid), newAccess); //Add new proto access along with original access this entity began with
    }

    /// <summary>
    /// Resize the chameleon item to match that of what it is copying
    /// </summary>
    protected void UpdateSize(EntityUid uid, EntityPrototype proto, ChameleonItemSizeComponent comp)
    {
        if (!TryComp(uid, out ItemComponent? itemComp))
            return;

        if (!proto.TryComp(out ItemComponent? itemProto, Factory))
        {
            _itemSystem.SetSize(uid, comp.NonItemSize, itemComp); //if target is not an item but chameleoning item is, use fallback size.
            _itemSystem.SetShape(uid, null, itemComp);
            return;
        }

        _itemSystem.SetSize(uid, itemProto.Size, itemComp);
        _itemSystem.SetShape(uid, itemProto.Shape, itemComp);
    }
    private void UpdateUi(EntityUid uid, ChameleonItemComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        var state = new ChameleonBoundUserInterfaceState(component.Slot, component.CopyTarget, component.Whitelist);
        _ui.SetUiState(uid, ChameleonUiKey.Key, state);
    }

    // Updates chameleon visuals and meta information.
    // This function is called on a server after user selected new outfit.
    // And after that on a client after state was updated.
    // This 100% makes sure that server and client have exactly same data.
    protected void UpdateVisuals(Entity<ChameleonItemComponent> ent)
    {
        if (string.IsNullOrEmpty(ent.Comp.CopyTarget) ||
            !ProtoMan.Resolve(ent.Comp.CopyTarget, out EntityPrototype? proto))
            return;

        UpdateSprite(ent, proto);
        var visualsCopied = false;

        // copy name and description, unless it's an ID card
        if (!HasComp<IdCardComponent>(ent))
        {
            var meta = MetaData(ent);
            _metaData.SetEntityName(ent, proto.Name, meta);
            _metaData.SetEntityDescription(ent, proto.Description, meta);
        }

        // item sprite logic
        if (TryComp(ent, out ItemComponent? item) &&
            proto.TryComp(out ItemComponent? otherItem, Factory))
        {
            _itemSystem.CopyVisuals(ent, otherItem, item, notifyVisualsChanged: false);
            visualsCopied = true;
        }
        else
        {
            if (item != null) //if the entity we're trying to turn into is not an item, but the chameleoning entity is, make sure we have *something* for a sprite.
            {
                var metaEnt = MetaData(ent).EntityPrototype;
                if (metaEnt != null && metaEnt.TryComp(out ItemComponent? itemProto, Factory))
                {
                    _itemSystem.CopyVisuals(ent, itemProto, item, notifyVisualsChanged: false);
                    visualsCopied = true;
                }
            }
        }

        // appearance data logic
        if (TryComp(ent, out AppearanceComponent? appearance) &&
            proto.TryComp(out AppearanceComponent? appearanceOther, Factory))
        {
            _appearance.AppendData(appearanceOther, ent.Owner);
            Dirty(ent.Owner, appearance);
        }

        // clothing sprite logic
        if (TryComp(ent, out ClothingComponent? clothing) &&
            proto.TryComp(out ClothingComponent? otherClothing, Factory))
        {
            _clothingSystem.CopyVisuals(ent, otherClothing, clothing, notifyVisualsChanged: false);
            visualsCopied = true;
        }

        // properly mark contraband
        if (proto.TryComp(out ContrabandComponent? contra, Factory))
        {
            EnsureComp<ContrabandComponent>(ent, out var current);
            _contraband.CopyDetails(ent, contra, current);
        }
        else
        {
            RemComp<ContrabandComponent>(ent);
        }

        if (visualsCopied)
            _itemSystem.VisualsChanged(ent);
    }

    private void UpdateIdentityBlocker(Entity<ChameleonItemComponent> ent, EntityPrototype proto)
    {
        if (proto.HasComp<IdentityBlockerComponent>(Factory))
            EnsureComp<IdentityBlockerComponent>(ent);
        else
            RemComp<IdentityBlockerComponent>(ent);

        if (ent.Comp.User != null)
            _identity.QueueIdentityUpdate(ent.Comp.User.Value);
    }

    protected virtual void UpdateSprite(EntityUid uid, EntityPrototype proto) { }

    /// <summary>
    /// Apply Prototype sprites, as well as update identity blocking, access, and size if appropriate, then update the UI to show selection.
    /// Ensure validation again at this point as well.
    /// </summary>
    public void SetSelectedPrototype(Entity<ChameleonItemComponent> ent, string? protoId, bool forceUpdate = false, bool validate = true)
    {
        // check that wasn't already selected
        // forceUpdate on component init ignores this check
        if (ent.Comp.CopyTarget == protoId && !forceUpdate)
            return;

        // make sure that it is valid change
        if (string.IsNullOrEmpty(protoId) || !ProtoMan.TryIndex(protoId, out EntityPrototype? proto))
            return;

        if (validate)
        {
            var valid = false;
            foreach (var flag in Enum.GetValues<SlotFlags>().ToArray()) //validation assumes a single flag, so check one at a time
            {
                if ((ent.Comp.Slot & flag) == 0 || flag <= SlotFlags.NONE || flag == SlotFlags.All)
                    continue;

                if (IsValidTarget(proto, flag, ent.Comp.Whitelist, (flag & NotClothingSlots) != 0))
                    valid = true;
            }
            if (valid == false)
                return;
        }

        ent.Comp.CopyTarget = protoId;
        if (TryComp(ent, out ChameleonItemAccessReaderComponent? chameleonAccessComp))
            UpdateAccess(ent, proto, chameleonAccessComp);
        if (TryComp(ent, out ChameleonItemSizeComponent? chameleonSizeComp))
            UpdateSize(ent, proto, chameleonSizeComp);
        UpdateIdentityBlocker(ent, proto);
        UpdateVisuals(ent);
        UpdateUi(ent);
        Dirty(ent);
    }

    #endregion
    #region Proto Validation

    /// <summary>
    ///     Check if this entity prototype is valid target for chameleon item.
    /// </summary>
    public bool IsValidTarget(EntityPrototype proto, SlotFlags chameleonSlot = SlotFlags.NONE, EntityWhitelist? whitelist = null, bool? isClothing = null)
    {
        // check if entity is valid
        if (proto.Abstract || proto.HideSpawnMenu)
            return false;

        // check if it is marked as valid chameleon target
        proto.TryComp(out TagComponent? tag, Factory);
        proto.TryComp(out WhitelistChameleonComponent? whitelistComp, Factory);

        //Is WhitelistChameleon Tag or valid WhitelistChameleonComponent present
        if (!(tag != null && _tag.HasTag(tag, WhitelistChameleonTag) || whitelistComp != null && whitelistComp.Valid))
            return false;

        //Are there supplementary tags and does the prototype have them
        if (whitelist != null && !(_whitelist.IsWhitelistPass(whitelist, proto) || whitelistComp != null && CheckWhitelistTags(whitelist, whitelistComp.Tags)))
            return false;

        proto.TryComp(out ClothingComponent? clothing, Factory);

        // if limiting to only clothing, do not allow non clothing or clothing without slots or clothing that does not match the assigned slot
        if (isClothing == true && (clothing == null || clothing.Slots == SlotFlags.NONE || (clothing.Slots & chameleonSlot) == 0))
            return false;

        // if not allowing clothing but item has clothing component, check to make sure its SlotFlag is only NONE or has SUITSTORAGE (EG: weapons which can be worn on the back)
        if (isClothing == false && clothing != null && (clothing.Slots & chameleonSlot) == 0)
            return false;

        return true;
    }

    /// <summary>
    /// Check a list of tags to see if any/all are in the whitelist
    /// </summary>
    private bool CheckWhitelistTags(EntityWhitelist? whitelist, List<ProtoId<TagPrototype>>? tags)
    {
        if (whitelist == null || whitelist.Tags == null || tags == null) //a whitelist and tags are expected
            return false;

        foreach (var whitelistTag in whitelist.Tags)
        {
            if (tags.Contains(whitelistTag))
            {
                if (!whitelist.RequireAll)
                    return true;
            }
            else
            {
                if (whitelist.RequireAll)
                    return false;
            }
        }

        if (whitelist.RequireAll)
            return true;
        else
            return false;
    }

    /// <summary>
    ///     Get a list of valid chameleon targets for these slots.
    /// </summary>
    public IEnumerable<EntProtoId> GetValidTargets(SlotFlags slot, EntityWhitelist? whitelist = null)
    {
        var validTargets = new List<EntProtoId>();
        foreach (var flag in Enum.GetValues<SlotFlags>().ToArray()) //_data[flag] assume a single SlotFlag, so check for each provided SlotFlag
        {
            if ((slot & flag) == 0 || flag <= SlotFlags.NONE || flag == SlotFlags.All)
                continue;

            foreach (var proto in _data[flag])
            {
                if (IsValidTarget(ProtoMan.Index(proto), flag, whitelist, (flag & NotClothingSlots) != 0) && !validTargets.Contains(proto))
                    validTargets.Add(proto);
            }
        }

        return validTargets;
    }

    /// <summary>
    ///     Get a random prototype for a given slot.
    /// </summary>
    public string GetRandomValidPrototype(SlotFlags slot, EntityWhitelist? whitelist = null)
    {
        return _random.Pick(GetValidTargets(slot, whitelist).ToList());
    }

    /// <summary>
    /// Get all entities and check for validity, assign them into a pre-prepared dictionary defined by SlotFlags
    /// Non-Clothing entities are assigned to the PREVENTEQUIP SlotFlag
    /// </summary>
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
                    if ((item.Slots & slot) == 0)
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
}
# endregion
