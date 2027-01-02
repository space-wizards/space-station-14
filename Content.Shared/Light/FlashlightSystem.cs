using System.Linq;
using Content.Shared.ActionBlocker;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;

namespace Content.Shared.Light;

/// <summary>
/// Defines which personal lights can be controlled with the flashlight key.
/// </summary>
public abstract partial class FlashlightSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedHandheldLightSystem _handheld = default!;
    [Dependency] private UnpoweredFlashlightSystem _unpowered = default!;

    [EventSubscription]
    private void OnToggleFlashlight(ToggleFlashlightEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } player ||
            !TryGetEntity(msg.Flashlight, out var light))
            return;

        if (!EnumerateLights(player).Contains(light.Value) ||
            !_interaction.IsAccessible(player, light.Value) ||
            !_actionBlocker.CanInteract(player, light.Value))
            return;

        if (HasComp<HandheldLightComponent>(light.Value))
            _handheld.TryToggleLight(light.Value, player);
        else
            _unpowered.TryToggleLight(light.Value, player);
    }

    protected IEnumerable<EntityUid> EnumerateLights(EntityUid player)
    {
        var slots = _inventory.GetSlotEnumerator(player);
        while (slots.MoveNext(out var slot))
        {
            if (slot.ContainedEntity is { } item && IsLight(item))
                yield return item;
        }

        foreach (var item in _hands.EnumerateHeld(player))
        {
            if (IsLight(item))
                yield return item;
        }

        if (IsLight(player))
            yield return player;
    }

    protected bool IsLight(EntityUid uid)
    {
        return HasComp<HandheldLightComponent>(uid) || HasComp<UnpoweredFlashlightComponent>(uid);
    }

    protected bool IsOn(EntityUid uid)
    {
        return TryComp<HandheldLightComponent>(uid, out var light)
            ? light.Activated
            : Comp<UnpoweredFlashlightComponent>(uid).LightOn;
    }
}
