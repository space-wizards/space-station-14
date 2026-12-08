using System.Linq;
using Content.Client.Stylesheets.Palette;
using Content.Client.UserInterface.Controls;
using Content.Shared.Changeling.Components;
using Content.Shared.Changeling.Systems;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Utility;

namespace Content.Client.Changeling.UI;

[UsedImplicitly]
public sealed partial class ChangelingTransformBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private SharedChangelingIdentitySystem _identity = default!;
    [Dependency] private ChangelingTransformSystem _transform = default!;
    private SimpleRadialMenu? _menu;
    private static readonly Color SelectedOptionBackground = Palettes.Green.Element.WithAlpha(128);
    private static readonly Color DisabledOptionBackground = Palettes.Slate.Element.WithAlpha(128);
    private static readonly Color SelectedOptionHoverBackground = Palettes.Green.HoveredElement.WithAlpha(128);
    private static readonly Color DisabledOptionHoverBackground = Palettes.Slate.HoveredElement.WithAlpha(128);

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<SimpleRadialMenu>();
        Update();
        _menu.OpenOverMouseScreenPosition();
    }

    public override void Update()
    {
        if (_menu == null)
            return;

        if (!EntMan.TryGetComponent<ChangelingIdentityComponent>(Owner, out var lingIdentity))
            return;

        var manualDrop = true;

        if (EntMan.TryGetComponent<ChangelingTransformComponent>(Owner, out var lingTransform))
            manualDrop = lingTransform.ManualDrop;

        var models = ConvertToButtons((Owner, lingIdentity), manualDrop);

        _menu.SetButtons(models);
    }

    private IEnumerable<RadialMenuOptionBase> ConvertToButtons(
        Entity<ChangelingIdentityComponent> ling,
        bool canDrop
    )
    {
        var identities = ling.Comp.ConsumedIdentities;
        var currentIdentity = ling.Comp.CurrentIdentity;

        // Checks if another identity effect is overwriting changelinghood. If it is, we pretend we have no identity currently equipped.
        var isCurrentIdentity = true;
        var canTransform = true;
        if (EntMan.TryGetComponent<ChangelingTransformedComponent>(ling.Owner, out var comp))
        {
            isCurrentIdentity = comp.CurrentKey == _transform.ChangelingTransformationKey;
            // also check if the priority is too strong for us
            if (EntMan.TryGetComponent<ChangelingTransformComponent>(ling.Owner, out var trans))
                canTransform = comp.CurrentPriority <= trans.TransformationIdentityPriority;
        }

        var buttons = new List<RadialMenuOptionBase>();
        var dropButtons = new List<RadialMenuOptionBase>();
        // To prevent dropping identities while having only one safe identity
        var hasDropOption = !(_identity.GetSafeIdentityCount(ling) <= 1);

        foreach (var identity in identities)
        {
            if (identity.Identity == null)
                continue;

            // Options for selecting identities.
            var option = new RadialMenuActionOption<NetEntity>(SendIdentitySelect, EntMan.GetNetEntity(identity.Identity.Value))
            {
                IconSpecifier = RadialMenuIconSpecifier.With(identity.Identity.Value),
                ToolTip = Loc.GetString("changeling-transform-bui-select-entity", ("entity", identity.Identity)),
                BackgroundColor = canTransform ? ((currentIdentity == identity.Identity && isCurrentIdentity) ? SelectedOptionBackground : null ) : DisabledOptionBackground, // mark as selected
                HoverBackgroundColor = canTransform ? ((currentIdentity == identity.Identity && isCurrentIdentity) ? SelectedOptionHoverBackground : null ) : DisabledOptionBackground,
            };
            buttons.Add(option);

            if (!hasDropOption)
                continue;

            // the changeling horror can't be dropped, and you can't drop your current identity
            var droppable = !EntMan.HasComponent<ChangelingUnremovableIdentityComponent>(identity.Identity) && currentIdentity != identity.Identity;

            // Options for dropping identities.
            var dropOption = new RadialMenuActionOption<NetEntity>(SendIdentityDrop, EntMan.GetNetEntity(identity.Identity.Value))
            {
                IconSpecifier = RadialMenuIconSpecifier.With(identity.Identity.Value),
                ToolTip = (currentIdentity == identity.Identity)
                    ? Loc.GetString("changeling-transform-bui-drop-identity-cannot-drop")
                    : Loc.GetString("changeling-transform-bui-drop-identity-entity", ("entity", identity.Identity)),
                BackgroundColor = droppable ? null : DisabledOptionBackground, // cannot drop your current identity
                HoverBackgroundColor = droppable ? null : DisabledOptionHoverBackground
            };
            dropButtons.Add(dropOption);
        }


        if (!hasDropOption)
            return buttons;


        // Menu category for dropping identities.
        var dropMenuButton = new RadialMenuNestedLayerOption(dropButtons)
        {
            IconSpecifier = RadialMenuIconSpecifier.With(new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/delete.svg.192dpi.png"))),
            ToolTip = Loc.GetString("changeling-transform-bui-drop-identity-menu"),
            Order = 0, // Explicit first option.
        };
        buttons.Add(dropMenuButton);

        return buttons;
    }

    private void SendIdentitySelect(NetEntity identityId)
    {
        SendPredictedMessage(new ChangelingTransformIdentitySelectMessage(identityId));
    }

    private void SendIdentityDrop(NetEntity identityId)
    {
        SendPredictedMessage(new ChangelingTransformIdentityDropMessage(identityId));
    }
}
