using Content.Client.UserInterface.Controls;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

[CommonSheetlet]
public sealed class SegmentDisplaySheetlet : Sheetlet<PalettedStylesheet>
{
    public override StyleRule[] GetRules(PalettedStylesheet sheet, object config)
    {
        var sevenSegmentFont = ResCache.GetResource<FontResource>("/Fonts/DSEG/DSEG7Classic-Regular.ttf");
        var fourteenSegmentFont = ResCache.GetResource<FontResource>("/Fonts/DSEG/DSEG14Classic-Regular.ttf");

        return
        [
            E<SegmentDisplay>()
                .Prop(Label.StylePropertyFont, sevenSegmentFont)
                .Prop(Label.StylePropertyFontColor, Color.FromHex("#4ADE80"))
                .Prop(SegmentDisplay.StylePropertyInactiveSegmentsColor, Color.FromHex("#22312C")),
            E<SegmentDisplay>()
                .Class(SegmentDisplay.StyleClassFourteenSegment)
                .Prop(Label.StylePropertyFont, fourteenSegmentFont)
        ];
    }
}
