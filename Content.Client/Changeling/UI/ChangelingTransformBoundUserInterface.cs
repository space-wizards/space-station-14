using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Content.Shared.Changeling.Components;
using Content.Shared.Changeling.Systems;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Utility;
using Robust.Shared.Configuration;
using Content.Shared.CCVar;

namespace Content.Client.Changeling.UI;

[UsedImplicitly]
public sealed partial class ChangelingTransformBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private SharedChangelingIdentitySystem _identity = default!;

    private SimpleRadialMenu? _menu;

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<SimpleRadialMenu>();
        if (!_cfg.GetCVar(CCVars.ControlRadialLocation))
            _menu.Track(Owner);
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
        var buttons = new List<RadialMenuOptionBase>();
        var dropButtons = new List<RadialMenuOptionBase>();
        // To prevent dropping identities while having only one safe identity
        var hasDropOption = !(_identity.GetSafeIdentityCount(ling) <= 1);

        foreach (var identity in identities)
        {
            if (identity.Identity == null)
                continue;

            // Options for selecting identities.
            var isSelected = currentIdentity == identity.Identity;
            var option = new RadialMenuActionOption<NetEntity>(SendIdentitySelect, EntMan.GetNetEntity(identity.Identity.Value))
            {
                IconSpecifier = RadialMenuIconSpecifier.With(identity.Identity.Value),
                ToolTip = Loc.GetString("changeling-transform-bui-select-entity", ("entity", identity.Identity)),
                IsSelected = isSelected,
                IsDisabled = isSelected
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
                ToolTip = isSelected
                    ? Loc.GetString("changeling-transform-bui-drop-identity-cannot-drop")
                    : Loc.GetString("changeling-transform-bui-drop-identity-entity", ("entity", identity.Identity)),
                IsDisabled = !droppable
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
