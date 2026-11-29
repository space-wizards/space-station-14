using Content.Client.Stylesheets.Palette;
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
        var slate = Palettes.Slate;
        return
        [
            // TODO: UNHARDCODE
            E<TextureButton>()
                .Class("RadialMenuButton")
                .Prop(TextureButton.StylePropertyTexture, btnNormalTex),
            E<TextureButton>()
                .Class("RadialMenuButton")
                .Pseudo(TextureButton.StylePseudoClassHover)
                .Prop(TextureButton.StylePropertyTexture, btnHoverTex),

            E<RadialMenuButtonWithSector>()
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, primaryPalette.Element.WithAlpha(128))
                .Prop(RadialMenuButtonWithSector.StylePropertyBorderColor, primaryPalette.Element.WithAlpha(220)),
            E<RadialMenuButtonWithSector>()
                .Pseudo(TextureButton.StylePseudoClassHover)
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, primaryPalette.HoveredElement.WithAlpha(128))
                .Prop(RadialMenuButtonWithSector.StylePropertyBorderColor, primaryPalette.HoveredElement.WithAlpha(128)),

            E<RadialMenuButtonWithSector>()
                .Class(StyleClass.RadialMenuButtonSelected)
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, positivePalette.Element.WithAlpha(128)),
            E<RadialMenuButtonWithSector>()
                .Class(StyleClass.RadialMenuButtonSelected)
                .Prop(RadialMenuButtonWithSector.StylePropertyBorderColor, positivePalette.Element.WithAlpha(128)),
            E<RadialMenuButtonWithSector>()
                .Class(StyleClass.RadialMenuButtonSelected)
                .Pseudo(TextureButton.StylePseudoClassHover)
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, positivePalette.HoveredElement.WithAlpha(128))
                .Prop(RadialMenuButtonWithSector.StylePropertyBorderColor, positivePalette.HoveredElement.WithAlpha(128)),

            E<RadialMenuButtonWithSector>()
                .Class(StyleClass.RadialMenuButtonDisabled)
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, slate.Element.WithAlpha(128)),
            E<RadialMenuButtonWithSector>()
                .Class(StyleClass.RadialMenuButtonDisabled)
                .Prop(RadialMenuButtonWithSector.StylePropertyBorderColor, slate.Element.WithAlpha(128)),
            E<RadialMenuButtonWithSector>()
                .Class(StyleClass.RadialMenuButtonDisabled)
                .Pseudo(TextureButton.StylePseudoClassHover)
                .Prop(RadialMenuButtonWithSector.StylePropertyBackgroundColor, slate.HoveredElement.WithAlpha(128))
                .Prop(RadialMenuButtonWithSector.StylePropertyBorderColor, slate.HoveredElement.WithAlpha(128)),

            E<TextureButton>()
                .Class("RadialMenuCloseButton")
                .Prop(TextureButton.StylePropertyTexture, closeNormalTex),
            E<TextureButton>()
                .Class("RadialMenuCloseButton")
                .Pseudo(TextureButton.StylePseudoClassHover)
                .Prop(TextureButton.StylePropertyTexture, closeHoverTex),

            E<TextureButton>()
                .Class("RadialMenuBackButton")
                .Prop(TextureButton.StylePropertyTexture, backNormalTex),
            E<TextureButton>()
                .Class("RadialMenuBackButton")
                .Pseudo(TextureButton.StylePseudoClassHover)
                .Prop(TextureButton.StylePropertyTexture, backHoverTex),
        ];
    }
}
