using Content.Client.UserInterface.Controls;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

[CommonSheetlet]
public sealed class SegmentDisplaySheetlet : Sheetlet<PalettedStylesheet>
{
    public const string StylePropertyFontSize = "font-size";
    public const string StylePropertyInactiveSegmentsColor = "inactive-segments-color";
    public const string StyleClassFourteenSegment = "SegmentDisplayFourteenSegment";

    public const int DefaultFontSize = 34;

    public override StyleRule[] GetRules(PalettedStylesheet sheet, object config)
    {
        var sevenSegmentFont = ResCache.GetResource<FontResource>("/Fonts/DSEG/DSEG7Classic-Bold.ttf");
        var fourteenSegmentFont = ResCache.GetResource<FontResource>("/Fonts/DSEG/DSEG14Classic-Bold.ttf");

        return
        [
            E<SegmentDisplay>()
                .Prop(Label.StylePropertyFont, sevenSegmentFont)
                .Prop(Label.StylePropertyFontColor, Color.FromHex("#4ADE80"))
                .Prop(StylePropertyInactiveSegmentsColor, Color.FromHex("#22312C"))
                .Prop(StylePropertyFontSize, DefaultFontSize),
            E<SegmentDisplay>()
                .Class(StyleClassFourteenSegment)
                .Prop(Label.StylePropertyFont, fourteenSegmentFont)
        ];
    }
}
