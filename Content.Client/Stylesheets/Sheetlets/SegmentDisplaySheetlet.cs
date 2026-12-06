using Content.Client.Resources;
using Content.Client.UserInterface.Controls;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

[CommonSheetlet]
public sealed class SegmentDisplaySheetlet : Sheetlet<PalettedStylesheet>
{
    public override StyleRule[] GetRules(PalettedStylesheet sheet, object config)
    {
        var sevenSegmentFont = ResCache.GetFont("/Fonts/DSEG/DSEG7Classic-Regular.ttf", size: 32);
        var fourteenSegmentFont = ResCache.GetFont("/Fonts/DSEG/DSEG14Classic-Regular.ttf", size: 32);

        return
        [
            E<SegmentDisplay>()
                .Prop(Label.StylePropertyFont, sevenSegmentFont)
                .Prop(SegmentDisplay.StylePropertyActiveSegmentsColor, Color.FromHex("#4ADE80"))
                .Prop(SegmentDisplay.StylePropertyInactiveSegmentsColor, Color.FromHex("#22312C")),
            E<SegmentDisplay>()
                .Class(SegmentDisplay.StyleClassFourteenSegment)
                .Prop(Label.StylePropertyFont, fourteenSegmentFont)
        ];
    }
}
