using Content.Client.UserInterface.Controls;
using Robust.Client.UserInterface;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

[CommonSheetlet]
public sealed class SegmentDisplaySheetlet : Sheetlet<PalettedStylesheet>
{
    public override StyleRule[] GetRules(PalettedStylesheet sheet, object config)
    {
        return
        [
            E<SegmentDisplay>()
                .Prop(SegmentDisplay.StylePropertyActiveColor, sheet.PositivePalette.Text)
                .Prop(SegmentDisplay.StylePropertyInactiveColor, sheet.PositivePalette.TextDark)
                .Prop(SegmentDisplay.StylePropertyBackgroundColor, sheet.SecondaryPalette.BackgroundDark)
                .Prop(SegmentDisplay.StylePropertyDigitAspectRatio, 0.625f)
                .Prop(SegmentDisplay.StylePropertyShowBackground, true)
                .Prop(SegmentDisplay.StylePropertyShowInactiveSegments, true)
        ];
    }
}
