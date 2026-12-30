using System.Diagnostics.CodeAnalysis;
using Content.Shared.Administration.Logs;
using Content.Shared.Cloning;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Events;
using Content.Shared.DeviceNetwork.Systems;
using Content.Shared.DragDrop;
using Content.Shared.Emag.Systems;
using Content.Shared.Popups;
using Content.Shared.Fax.Components;
using Content.Shared.GameTicking;
using Content.Shared.Labels.Components;
using Content.Shared.Labels.EntitySystems;
using Content.Shared.Paper;
using Content.Shared.Power;
using Content.Shared.UserInterface;
using Content.Shared.Whitelist;
using JetBrains.Annotations;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared.Fax;
/// <summary>
/// System for handling the sending of entities through fax machines.
/// </summary>
public abstract partial class FaxSystem : EntitySystem
{
    [Dependency] protected ISharedAdminLogManager AdminLogger = default!;
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedCloningSystem _cloning = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] protected EmagSystem Emag = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private LabelSystem _labelSystem = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private PaperSystem _paperSystem = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] protected SharedAudioSystem AudioSystem = default!;
    [Dependency] private DeviceNetworkSystem _deviceNetwork = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] private SharedTransformSystem _xForm = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    [Dependency] private EntityQuery<FaxableObjectComponent> _faxableQuery;
    [Dependency] private EntityQuery<FaxecuteComponent> _faxecuteQuery;
    [Dependency] protected EntityQuery<FaxMachineComponent> FaxQuery;

    private const string PaperSlotId = "Paper";
    public const string PaperId = "Paper";
    public const string OfficePaperId = "PaperOffice";

    // We can't predict power shutting off, so we just let the animation continue if power gets cut out.
    // If that ever changes, have this animation pause cause it would be pretty funny.
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<FaxMachineComponent>();
        while (query.MoveNext(out var uid, out var fax))
        {
            // Fax is doing nothing. Do nothing in return.
            if (fax.State == FaxState.Idle)
                continue;

            ProcessPrint((uid, fax));
            ProcessInsertion((uid, fax));
            ProcessSendingTimeout((uid, fax));

            UpdateAppearance((uid, fax));
        }
    }

    private void ProcessPrint(Entity<FaxMachineComponent> fax)
    {
        if (!fax.Comp.State.HasFlag(FaxState.Printing) || Timing.CurTime < fax.Comp.PrintTimeEnd)
            return;

        PrintFromQueue(fax);
        if (fax.Comp.PrintingQueue.Count == 0)
        {
            fax.Comp.State &= ~FaxState.Printing;
            DirtyField(fax.AsNullable(), nameof(FaxMachineComponent.State));
            return;
        }

        StartPrint(fax);
    }

    private void ProcessInsertion(Entity<FaxMachineComponent> fax)
    {
        if (!fax.Comp.State.HasFlag(FaxState.Inserting) || Timing.CurTime < fax.Comp.InsertionEnd)
            return;

        FinishInsert(fax);
        UpdateUserInterface(fax);
    }

    private void ProcessSendingTimeout(Entity<FaxMachineComponent> fax)
    {
        if (!fax.Comp.State.HasFlag(FaxState.Processing) || PrintCooldown(fax))
            return;

        fax.Comp.State &= ~FaxState.Processing;
        DirtyField(fax.AsNullable(), nameof(FaxMachineComponent.State));
        UpdateUserInterface(fax);
    }

    [SubscribeLocalEvent]
    private void AfterAutoHandleState(Entity<FaxMachineComponent> fax, ref AfterAutoHandleStateEvent args)
    {
        // Required for PONG payload :P
        UpdateUserInterface(fax);
    }

    [SubscribeLocalEvent]
    private void OnComponentInit(Entity<FaxMachineComponent> entity, ref ComponentInit args)
    {
        _itemSlots.AddItemSlot(entity.Owner, PaperSlotId, entity.Comp.PaperSlot);
        UpdateAppearance(entity);
    }

    [SubscribeLocalEvent]
    private void OnComponentRemove(Entity<FaxMachineComponent> fax, ref ComponentRemove args)
    {
        _itemSlots.RemoveItemSlot(fax.Owner, fax.Comp.PaperSlot);
        // TODO: Send this when power goes out!
        var payload = new FaxShutdownPayload();
        _deviceNetwork.SendPacket(fax.Owner, null, ref payload);

        // Don't leave hanging entities in nullspace!
        while (fax.Comp.PrintingQueue.TryDequeue(out var queue))
        {
            Del(GetEntity(queue.Printout));
        }
    }

    [SubscribeLocalEvent(after: [typeof(DeviceNetworkSystem)])]
    private void OnMapInit(Entity<FaxMachineComponent> fax, ref MapInitEvent args)
    {
        Refresh(fax);
    }

    [SubscribeLocalEvent]
    private void OnCanDrag(Entity<FaxableObjectComponent> fax, ref CanDragEvent args)
    {
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnCanDragDrop(Entity<FaxMachineComponent> fax, ref CanDropTargetEvent args)
    {
        if (args.Handled || !_itemSlots.CanInsert(fax.Owner, fax.Comp.PaperSlot, args.Dragged, args.User))
            return;

        args.CanDrop = true;
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnDragDropped(Entity<FaxMachineComponent> fax, ref DragDropTargetEvent args)
    {
        _itemSlots.TryInsert(fax.Owner, fax.Comp.PaperSlot, args.Dragged, args.User);
    }

    [SubscribeLocalEvent]
    private void OnItemInserted(Entity<FaxMachineComponent> fax, ref EntInsertedIntoContainerMessage args)
    {
        if (Timing.ApplyingState || !fax.Comp.Initialized || args.Container.ID != fax.Comp.PaperSlot.ID)
            return;

        Insert(fax);
        UpdateUserInterface(fax);
    }

    [SubscribeLocalEvent]
    private void OnItemRemoved(Entity<FaxMachineComponent> fax, ref EntRemovedFromContainerMessage args)
    {
        if (!fax.Comp.Initialized || args.Container.ID != fax.Comp.PaperSlot.ID)
            return;

        if (!Timing.ApplyingState)
        {
            FinishInsert(fax);
            UpdateAppearance(fax);
        }

        UpdateUserInterface(fax);
    }

    private void Insert(Entity<FaxMachineComponent> fax)
    {
        fax.Comp.InsertionEnd = fax.Comp.InsertionTime + Timing.CurTime;
        fax.Comp.State |= FaxState.Inserting;

        if (_faxableQuery.TryComp(fax.Comp.PaperSlot.Item, out var faxable) && faxable.InsertingState != null)
        {
            _appearance.SetData(fax, FaxMachineVisuals.Inserting, faxable.InsertingState);
        }
        else
        {
            _appearance.RemoveData(fax, FaxMachineVisuals.Inserting);
        }

        _itemSlots.SetLock(fax.Owner, fax.Comp.PaperSlot, true);
        DirtyFields(fax.AsNullable(), null, nameof(FaxMachineComponent.State), nameof(FaxMachineComponent.InsertionEnd));
        UpdateAppearance(fax);
    }

    private void FinishInsert(Entity<FaxMachineComponent> fax)
    {
        fax.Comp.State &= ~FaxState.Inserting;
        DirtyField(fax.AsNullable(), nameof(FaxMachineComponent.State));
        _itemSlots.SetLock(fax.Owner, fax.Comp.PaperSlot, false);
    }

    // TODO: One day this should pause the print, but at the moment it's not worth the extra complexity :P
    [SubscribeLocalEvent]
    private void OnPowerChanged(Entity<FaxMachineComponent> fax, ref PowerChangedEvent args)
    {
        if (args.Powered)
        {
            _itemSlots.SetLock(fax.Owner, fax.Comp.PaperSlot, false);
            // Update devices now that we can send pings again.
            Refresh(fax);
            UpdateAppearance(fax);
            return;
        }

        if ((fax.Comp.State & FaxState.Inserting) != 0)
        {
            _itemSlots.TryEject(fax, fax.Comp.PaperSlot, null, out _, true);
            UpdateAppearance(fax);
        }

         // Lock slot when power is off
         var payload = new FaxShutdownPayload();
         _deviceNetwork.SendPacket(fax.Owner, null, ref payload);
         _itemSlots.SetLock(fax.Owner, fax.Comp.PaperSlot, true);
    }

    [SubscribeLocalEvent]
    private void OnPingPayload(Entity<FaxMachineComponent> fax, ref DeviceNetworkPacketEvent<FaxPingPayload> args)
    {
        var opposingForce = Emag.CheckFlag(fax.Owner, EmagType.Interaction) ^ args.Data.IsSyndicate;
        if (!opposingForce)
            AddDestination(fax, args.SenderAddress, args.Data.FaxName);
        else if (!fax.Comp.ResponsePings)
            return;

        var pong = new FaxPongPayload(fax.Comp.Name);

        _deviceNetwork.SendPacket(fax.Owner, args.SenderAddress, ref pong);
    }

    [SubscribeLocalEvent]
    private void OnPongPayload(Entity<FaxMachineComponent> fax, ref DeviceNetworkPacketEvent<FaxPongPayload> args)
    {
        AddDestination(fax, args.SenderAddress, args.Data.FaxName);
    }

    [SubscribeLocalEvent]
    private void OnRemovePayload(Entity<FaxMachineComponent> fax, ref DeviceNetworkPacketEvent<FaxShutdownPayload> args)
    {
        fax.Comp.KnownFaxes.Remove(args.SenderAddress);
        DirtyField(fax.AsNullable(), nameof(FaxMachineComponent.KnownFaxes));

        if (fax.Comp.DestinationAddress != args.SenderAddress)
            return;

        fax.Comp.DestinationAddress = fax.Comp.KnownFaxes.FirstOrNull()?.Key;
        DirtyField(fax.AsNullable(), nameof(FaxMachineComponent.DestinationAddress));
    }

    [SubscribeLocalEvent]
    private void OnPrintPayload(Entity<FaxMachineComponent> fax, ref DeviceNetworkPacketEvent<FaxPayload> args)
    {
        Receive((fax, fax), args.Data);
    }

    [SubscribeLocalEvent]
    private void OnToggleInterface(Entity<FaxMachineComponent> fax, ref AfterActivatableUIOpenEvent args)
    {
        UpdateUserInterface(fax);
    }

    [SubscribeLocalEvent]
    private void OnFileButtonPressed(Entity<FaxMachineComponent> fax, ref FaxFileMessage args)
    {
        args.Label = args.Label?[..Math.Min(args.Label.Length, FaxFileMessageValidation.MaxLabelSize)];
        args.Content = args.Content[..Math.Min(args.Content.Length, FaxFileMessageValidation.MaxContentSize)];
        PrintFile(fax, ref args);
    }

    [SubscribeLocalEvent]
    private void OnCopyButtonPressed(Entity<FaxMachineComponent> fax, ref FaxCopyMessage args)
    {
        Copy(fax, args.Actor);
    }

    [SubscribeLocalEvent]
    private void OnSendButtonPressed(Entity<FaxMachineComponent> fax, ref FaxSendMessage args)
    {
        Send(fax, args.Actor);
    }

    [SubscribeLocalEvent]
    private void OnRefreshButtonPressed(Entity<FaxMachineComponent> fax, ref FaxRefreshMessage args)
    {
        Refresh(fax);
    }

    [SubscribeLocalEvent]
    private void OnDestinationSelected(Entity<FaxMachineComponent> fax, ref FaxDestinationMessage args)
    {
        SetDestination(fax, args.Address);
    }

    private void UpdateAppearance(Entity<FaxMachineComponent> fax)
    {
        _appearance.SetData(fax, FaxMachineVisuals.VisualState, fax.Comp.State);
    }

    protected void UpdateUserInterface(Entity<FaxMachineComponent> fax)
    {
        if (_ui.TryGetOpenUi(fax.Owner, FaxUiKey.Key, out var ui))
            ui.Update();
    }

    private void Faxecute(Entity<FaxMachineComponent> fax, EntityUid? target = null)
    {
        target ??= fax.Comp.PaperSlot.Item;

        if (target == null || !_faxecuteQuery.TryComp(fax, out var faxecute))
            return;

        var damageSpec = faxecute.Damage;
        _damageable.ChangeDamage(target.Value, damageSpec);
        Popup.PopupEntity(Loc.GetString("fax-machine-popup-error", ("target", fax)), fax, PopupType.LargeCaution);
    }

    private void AddDestination(Entity<FaxMachineComponent> fax, DeviceAddress address, string name)
    {
        fax.Comp.KnownFaxes[address] = name;
        DirtyField(fax.AsNullable(), nameof(FaxMachineComponent.KnownFaxes));

        if (fax.Comp.DestinationAddress == null)
            SetDestination(fax, address);
    }

    /// <summary>
    /// Set fax destination address without checking if it's known.
    /// </summary>
    private void SetDestination(Entity<FaxMachineComponent> fax, DeviceAddress destAddress)
    {
        fax.Comp.DestinationAddress = destAddress;
        DirtyField(fax.AsNullable(), nameof(FaxMachineComponent.DestinationAddress));
        UpdateUserInterface(fax);
    }

    /// <summary>
    /// Clears current known fax info and pings the network.
    /// If Emagged <see cref="EmagSystem"/>, adds special data to payload to identify as a Syndicate fax.
    /// </summary>
    protected void Refresh(Entity<FaxMachineComponent> fax)
    {
        // Device network not predicted...
        if (_net.IsClient)
            return;

        fax.Comp.DestinationAddress = null;
        fax.Comp.KnownFaxes.Clear();

        var payload = new FaxPingPayload(fax.Comp.Name, Emag.CheckFlag(fax, EmagType.Interaction));

        _deviceNetwork.SendPacket(fax.Owner, null, ref payload);
        DirtyFields(fax.AsNullable(), null, nameof(FaxMachineComponent.KnownFaxes), nameof(FaxMachineComponent.DestinationAddress));
    }

    private void PrintFile(Entity<FaxMachineComponent> fax, ref FaxFileMessage args)
    {
        PrintFile(fax, args.Content, args.OfficePaper, args.Label, args.Actor);
    }

    /// <summary>
    /// Makes fax print from a file from the computer. A timeout is set after copying,
    /// which is shared by the send button.
    /// </summary>
    private void PrintFile(Entity<FaxMachineComponent> fax, string content, bool officePaper, string? label = null, EntityUid? actor = null)
    {
        if (PrintCooldown(fax))
            return;

        var prototype = officePaper ? fax.Comp.PrintOfficePaperId : fax.Comp.PrintPaperId;

        var printout = GetPayload(content, label, prototype: prototype);
        EnqueuePrint(fax, printout);
        PrintTimeout(fax);
        UpdateUserInterface(fax);

        // Unfortunately, since a paper entity does not yet exist, we have to emulate what LabelSystem will do.
        AdminLogger.Add(LogType.Action,
            LogImpact.Low,
            $"{ToPrettyString(actor):actor} " +
            $"added print job to \"{fax.Comp.Name}\" {ToPrettyString(fax):tool} " +
            $"of {ToPrettyString(printout.Printout)}: {content}");
    }

    /// <summary>
    /// Returns a FaxPayload which can be sent through the fax network based on a specific FaxPrintout
    /// This WILL spawn an entity in nullspace so if you don't send it to a fax machine, it WILL leak.
    /// Simply write perfect code or perish.
    /// </summary>
    /// <param name="printout">Fax Printout we are sending</param>
    /// <param name="prototype">Prototype of the entity being created</param>
    /// <returns>The Payload we will be sending to a fax machine.</returns>
    [PublicAPI]
    public FaxPayload GetPayload(FaxPrintout printout, string prototype = PaperId)
    {
        var paper = Spawn(prototype);
        var meta = MetaData(paper);
        FlagPredicted((paper, meta));
        if (printout.Name != null)
            _metaData.SetEntityName(paper, printout.Name, meta);

        if (printout.Label != null)
            _labelSystem.Label(paper, printout.Label);

        if (!TryComp<PaperComponent>(paper, out var paperComp))
            return new FaxPayload(GetNetEntity(paper), printout.Sender);

        if (printout.Content != null)
            _paperSystem.SetContent((paper, paperComp), printout.Content);
        paperComp.EditingDisabled = printout.Locked;

        if (printout.StampState == null)
            return new FaxPayload(GetNetEntity(paper), printout.Sender);

        foreach (var stamp in printout.StampedBy)
        {
            _paperSystem.TryStamp((paper, paperComp), stamp, printout.StampState);
        }

        return new FaxPayload(GetNetEntity(paper), printout.Sender);
    }

    private FaxPayload GetPayload(string content, string? label = null, string? sender = null, string prototype = PaperId)
    {
        var name = Loc.GetString("fax-machine-printed-paper-name");
        var paper = Spawn(prototype);
        var meta = MetaData(paper);
        FlagPredicted((paper, meta));
        _paperSystem.SetContent(paper, content);
        _metaData.SetEntityName(paper, name, meta);
        _labelSystem.Label(paper, label);

        return new FaxPayload(GetNetEntity(paper), sender);
    }

    /// <summary>
    /// Checks if a fax machine is subject to a printing cooldown. Helps prevent entity spam.
    /// </summary>
    [PublicAPI]
    public bool PrintCooldown(Entity<FaxMachineComponent> fax)
    {
        return Timing.CurTime < fax.Comp.NextPrintTime;
    }

    /// <summary>
    /// Checks if the entity inserted into this fax can be faxed. Aka, copied to sent!
    /// </summary>
    /// <param name="fax">Fax machine we're checking.</param>
    /// <param name="paper">Resolved entity we can send</param>
    /// <returns>Returns true if there is an entity inserted, and this machine can fax it!</returns>
    [PublicAPI]
    public bool CanFax(Entity<FaxMachineComponent> fax, [NotNullWhen(true)] out EntityUid? paper)
    {
        return TryGetInserted(fax, out paper) && _whitelist.IsWhitelistPassOrNull(fax.Comp.Whitelist, paper.Value);
    }

    /// <summary>
    /// Checks if the fax machine buttons are currently interactable.
    /// </summary>
    /// <param name="fax">Fax machine</param>
    /// <param name="paper">Inserted entity if it exists</param>
    /// <returns>True if the fax is not subject to an interaction cooldown, and it has an item inserted, and that the item is fully inserted!</returns>
    [PublicAPI]
    public bool TryGetInserted(Entity<FaxMachineComponent> fax, [NotNullWhen(true)] out EntityUid? paper)
    {
        paper = null;
        if (fax.Comp.State.HasFlag(FaxState.Inserting))
            return false;

        paper = GetInserted(fax);
        return paper != null;
    }

    /// <summary>
    /// Gets the item inserted into this fax machine's paper slot if it exists!
    /// </summary>
    [PublicAPI]
    public EntityUid? GetInserted(Entity<FaxMachineComponent> fax)
    {
        return fax.Comp.PaperSlot.Item;
    }

    /// <summary>
    /// Checks if the send button should be disabled for this fax.
    /// </summary>
    /// <param name="fax">Fax machine we're checking</param>
    /// <returns>True if this fax button's send machine should be disabled!</returns>
    [PublicAPI]
    public bool SendDisabled(Entity<FaxMachineComponent> fax)
    {
        return fax.Comp.DestinationAddress == null || PrintCooldown(fax);
    }

    /// <summary>
    /// Copies the paper in the fax. A timeout is set after copying,
    /// which is shared by the send button.
    /// </summary>
    private void Copy(Entity<FaxMachineComponent> fax, EntityUid? actor)
    {
        if (PrintCooldown(fax))
            return;

        if (!CanFax(fax, out var paper))
        {
            Faxecute(fax, paper);
            return;
        }

        PrintTimeout(fax);
        if (!_cloning.TryClone(paper.Value, null, fax.Comp.Settings, out var copied))
            return;

        EnqueuePrint(fax, copied.Value);
        UpdateUserInterface(fax);

        AdminLogger.Add(LogType.Action,
            LogImpact.Low,
            $"{ToPrettyString(actor):actor} " +
            $"added copy job to \"{fax.Comp.Name}\" {ToPrettyString(fax):tool} " +
            $"of {ToPrettyString(fax):subject}: {_paperSystem.GetContent(copied.Value)}");
    }

    /// <summary>
    /// Sends message to addressee if paper is set and a known fax is selected
    /// A timeout is set after sending, which is shared by the copy button.
    /// </summary>
    private void Send(Entity<FaxMachineComponent> fax, EntityUid? user)
    {
        if (SendDisabled(fax))
            return;

        if (!CanFax(fax, out var sendEntity))
        {
            Faxecute(fax, sendEntity);
            return;
        }

        if (fax.Comp.DestinationAddress == null)
            return;

        if (!fax.Comp.KnownFaxes.TryGetValue(fax.Comp.DestinationAddress.Value, out var faxName))
            return;

        PrintTimeout(fax);
        if (!_cloning.TryClone(sendEntity.Value, null, fax.Comp.Settings, out var sent))
            return;

        if (fax.Comp.AddSenderInfo && HasComp<PaperComponent>(sent.Value))
        {
            var faxMachineAddress = TryComp<DeviceNetworkComponent>(fax, out var deviceNetworkComponent)
                ? DeviceLocalizationHelpers.GetAddressFromId(deviceNetworkComponent)
                : Loc.GetString("device-address-unknown");

            var time = _gameTicker.RoundDuration();
            var timeString = TimeSpan.FromSeconds(Math.Truncate(time.TotalSeconds)).ToString();

            var content = "\n";
            content += Loc.GetString(fax.Comp.SenderInfo,
                ("sender_name", fax.Comp.Name),
                ("sender_addr", faxMachineAddress),
                ("recipient_name", faxName),
                ("recipient_addr", fax.Comp.DestinationAddress),
                ("time", timeString)
            );
            _paperSystem.AddContent(sent.Value, content);
        }

        var payload = new FaxPayload(GetNetEntity(sent.Value), fax.Comp.Name);

        _deviceNetwork.SendPacket(fax.Owner, fax.Comp.DestinationAddress, ref payload);

        AdminLogger.Add(LogType.Action,
            LogImpact.Low,
            $"{ToPrettyString(user):actor} " +
            $"sent fax from \"{fax.Comp.Name}\" {ToPrettyString(fax):tool} " +
            $"to \"{faxName}\" ({fax.Comp.DestinationAddress}) " +
            $"of {ToPrettyString(sent):subject}: {_paperSystem.GetContent(sent.Value)}");

        AudioSystem.PlayPredicted(fax.Comp.SendSound, fax, user);
        UpdateUserInterface(fax);
    }

    /// <summary>
    /// Accepts a new message and adds it to the queue to print
    /// If has parameter "notifyAdmins" also output a special message to admin chat.
    /// </summary>
    [PublicAPI]
    public void Receive(Entity<FaxMachineComponent?> fax, FaxPayload payload)
    {
        if (!FaxQuery.Resolve(fax, ref fax.Comp))
            return;

        var faxName = payload.SenderName ?? Loc.GetString("fax-machine-popup-source-unknown");

        Popup.PopupEntity(Loc.GetString("fax-machine-popup-received", ("from", faxName)), fax);

        if (fax.Comp.NotifyAdmins)
            NotifyAdmins(faxName);

        // Can't predict this atm...
        EnqueuePrint((fax, fax.Comp), payload);
    }

    private void PrintTimeout(Entity<FaxMachineComponent> fax)
    {
        fax.Comp.NextPrintTime = Timing.CurTime + fax.Comp.InteractionTimeout;
        fax.Comp.State |= FaxState.Processing;
        DirtyFields(fax.AsNullable(), null, nameof(FaxMachineComponent.NextPrintTime), nameof(FaxMachineComponent.State));
    }

    private void EnqueuePrint(Entity<FaxMachineComponent> fax, EntityUid printout, string? sender = null)
    {
        EnqueuePrint(fax, new FaxPayload(GetNetEntity(printout), sender));
    }

    private void EnqueuePrint(Entity<FaxMachineComponent> fax, FaxPayload print)
    {
        fax.Comp.PrintingQueue.Enqueue(print);
        DirtyField(fax.AsNullable(), nameof(FaxMachineComponent.PrintingQueue));

        // First item in the list, start printing!
        if (fax.Comp.PrintingQueue.Count == 1)
            StartPrint(fax);
    }

    private void StartPrint(Entity<FaxMachineComponent> fax)
    {
        fax.Comp.PrintTimeEnd = Timing.CurTime + fax.Comp.PrintingTime;
        fax.Comp.State |= FaxState.Printing;
        UpdateAppearance(fax);
        DirtyFields(fax.AsNullable(), null, nameof(FaxMachineComponent.PrintTimeEnd), nameof(FaxMachineComponent.State));

        // Can't predict audio because cloning isn't predicted B);
        if (_net.IsServer)
            AudioSystem.PlayPvs(fax.Comp.PrintSound, fax);
    }

    private void PrintFromQueue(Entity<FaxMachineComponent> fax)
    {
        EntityUid printout;
        do
        {
            if (!fax.Comp.PrintingQueue.TryDequeue(out var queued))
                return;

            DirtyField(fax.AsNullable(), nameof(FaxMachineComponent.PrintingQueue));
            printout = GetEntity(queued.Printout);
        } while (printout == EntityUid.Invalid); // Error handling for badly predicted or deleted entities!

        _xForm.SetCoordinates(printout, Transform(fax).Coordinates);

        AdminLogger.Add(LogType.Action, LogImpact.Low, $"\"{fax.Comp.Name}\" {ToPrettyString(fax):tool} printed {ToPrettyString(printout):subject}: {_paperSystem.GetContent(printout)}");
        UpdateUserInterface(fax);
    }

    protected abstract void NotifyAdmins(string faxName);
}

[Serializable, NetSerializable]
public enum FaxUiKey : byte
{
    Key
}

[DataDefinition]
public readonly partial record struct FaxPrintout(string? Content, string? Name)
{
    [DataField]
    public readonly string? Content = Content;

    [DataField]
    public readonly string? Name = Name;

    [DataField]
    public readonly string? Label;

    [DataField(required: true)]
    public readonly EntProtoId PrototypeId = default!;

    [DataField]
    public readonly string? Sender;

    [DataField]
    public readonly string? StampState;

    [DataField]
    public readonly List<StampDisplayInfo> StampedBy = new ();

    [DataField]
    public readonly bool Locked;

    public FaxPrintout(string? Content, string? Name, string? Label, string? Sender) : this(Content, Name)
    {
        this.Label = Label;
        this.Sender = Sender;
    }

    public FaxPrintout(string? content, string? name, string? label, string? prototypeId, string? stampState, List<StampDisplayInfo> stampedBy, bool locked = true, string? senderFaxName = null)
        : this(content, name)
    {
        Label = label;
        PrototypeId = prototypeId ?? "";
        Sender = senderFaxName;
        StampState = stampState;
        StampedBy = stampedBy;
        Locked = locked;
    }
}

[Serializable, NetSerializable]
public sealed class FaxFileMessage(string? label, string content, bool officePaper) : BoundUserInterfaceMessage
{
    public string? Label = label;
    public string Content = content;
    public bool OfficePaper = officePaper;
}

public static class FaxFileMessageValidation
{
    public const int MaxLabelSize = HandLabelerComponent.MaxLabelLength; // parity with Content.Server.Labels.Components.HandLabelerComponent.MaxLabelChars
    public const int MaxContentSize = 10000;
}

[Serializable, NetSerializable]
public sealed class FaxCopyMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class FaxSendMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class FaxRefreshMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class FaxDestinationMessage(DeviceAddress address) : BoundUserInterfaceMessage
{
    public DeviceAddress Address { get; } = address;
}
