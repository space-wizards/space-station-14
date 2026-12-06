using Content.Client.Stylesheets.SheetletConfigs;
using Content.Client.Stylesheets.Stylesheets;
using Content.Client.UserInterface.Controls;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

[CommonSheetlet]
public sealed class RadialMenuSheetlet<T> : Sheetlet<T> where T: PalettedStylesheet, IRadialMenuConfig
{
    public override StyleRule[] GetRules(T sheet, object config)
    {
        IRadialMenuConfig radialCfg = sheet;

        var btnNormalTex = sheet.GetTextureOr(radialCfg.ButtonNormalPath, NanotrasenStylesheet.TextureRoot);
        var btnHoverTex = sheet.GetTextureOr(radialCfg.ButtonHoverPath, NanotrasenStylesheet.TextureRoot);
        var closeNormalTex = sheet.GetTextureOr(radialCfg.CloseNormalPath, NanotrasenStylesheet.TextureRoot);
        var closeHoverTex = sheet.GetTextureOr(radialCfg.CloseHoverPath, NanotrasenStylesheet.TextureRoot);
        var backNormalTex = sheet.GetTextureOr(radialCfg.BackNormalPath, NanotrasenStylesheet.TextureRoot);
        var backHoverTex = sheet.GetTextureOr(radialCfg.BackHoverPath, NanotrasenStylesheet.TextureRoot);

        var primaryPalette = sheet.PrimaryPalette;
        var positivePalette = sheet.PositivePalette;
        var secondaryPalette = sheet.SecondaryPalette;
        return
        [
            // TODO: UNHARDCODE
            E<TextureButton>()
                .Class("RadialMenuButton")
                .Prop(TextureButton.StylePropertyTexture, btnNormalTex),
            E<TextureButton>()
                .Class("RadialMenuButton")
                .PseudoHovered()
                .Prop(TextureButton.StylePropertyTexture, btnHoverTex),

            E<RadialMenuButtonWithSector>()
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, primaryPalette.Element.WithAlpha(128))
                .Prop(RadialMenuButtonWithSector.StylePropertyBorderColor, new Color(173, 216, 230, 70))
                // separator overlaps with background so its color + background color ideally should be color of border,
                // but its really non-trivial to calculate...
                .Prop(RadialMenuButtonWithSector.StylePropertySeparatorColor, new Color(128, 128, 128, 128)),
            E<RadialMenuButtonWithSector>()
                .PseudoHovered()
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, primaryPalette.HoveredElement.WithAlpha(128))
                .Prop(RadialMenuButtonWithSector.StylePropertyBorderColor, new Color(87, 91, 127, 128)),

            E<RadialMenuButtonWithSector>()
                .Pseudo(RadialMenuButton.PseudoClassActive)
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, positivePalette.Element.WithAlpha(128)),
            E<RadialMenuButtonWithSector>()
                .Pseudo(RadialMenuButton.PseudoClassActive, ContainerButton.StylePseudoClassHover)
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, positivePalette.HoveredElement.WithAlpha(128)),

            E<RadialMenuButtonWithSector>()
                .Class(StyleClass.Negative)
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, secondaryPalette.Element.WithAlpha(128)),
            E<RadialMenuButtonWithSector>()
                .Class(StyleClass.Negative)
                .PseudoHovered()
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, secondaryPalette.HoveredElement.WithAlpha(128)),

            E<TextureButton>()
                .Class("RadialMenuCloseButton")
                .Prop(TextureButton.StylePropertyTexture, closeNormalTex),
            E<TextureButton>()
                .Class("RadialMenuCloseButton")
                .PseudoHovered()
                .Prop(TextureButton.StylePropertyTexture, closeHoverTex),

            E<TextureButton>()
                .Class("RadialMenuBackButton")
                .Prop(TextureButton.StylePropertyTexture, backNormalTex),
            E<TextureButton>()
                .Class("RadialMenuBackButton")
                .PseudoHovered()
                .Prop(TextureButton.StylePropertyTexture, backHoverTex),
        ];
    }
}
