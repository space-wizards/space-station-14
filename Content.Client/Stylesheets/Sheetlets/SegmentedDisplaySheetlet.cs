using Content.Client.UserInterface.Controls;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

[CommonSheetlet]
public sealed class SegmentedDisplaySheetlet : Sheetlet<PalettedStylesheet>
{
    public override StyleRule[] GetRules(PalettedStylesheet sheet, object config)
    {
        var seg7Font = ResCache.GetResource<FontResource>("/Fonts/DSEG/DSEG7Classic-Bold.ttf");

        return
        [
            E<SegmentedDisplay>()
                .Prop(Label.StylePropertyFont, seg7Font)
                .Prop(SegmentedDisplay.StylePropertyActiveColor, Color.FromHex("#4CB397"))// sheet.PositivePalette.Text)
                .Prop(SegmentedDisplay.StylePropertyInactiveColor, sheet.PositivePalette.TextDark.WithAlpha(20))
                .Prop(SegmentedDisplay.StylePropertyBackgroundColor, sheet.SecondaryPalette.BackgroundDark)
                .Prop(SegmentedDisplay.StylePropertyShowBackground, true)
                .Prop(SegmentedDisplay.StylePropertyShowInactiveSegments, true)
        ];
    }
}
