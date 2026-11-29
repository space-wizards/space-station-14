namespace Content.Client.Stylesheets;

///
/// <summary>
///     A collection of public reusable style classes. These should be general purpose (Not specific to only one element
///     or Ui).
/// </summary>
/// <remarks>
///     It is named `StyleClass` as opposed to `StyleClasses` because `StyleClasses` is a field on `Control` so it made
///     it a pain to reference this class from a `Control`. (Weird name is worth typing `StyleClass.OpenBoth` vs.
///     `Stylesheets.Styleclasses.OpenBoth`)
/// </remarks>
public static class StyleClass
{
    // These style classes affect more than one type of element
    public const string Positive = "positive";
    public const string Negative = "negative";
    public const string Highlight = "highlight";

    public const string StatusGood = "status-good"; //          Status.GetStatusColor(1.0f)
    public const string StatusOkay = "status-okay"; //          Status.GetStatusColor(0.75f)
    public const string StatusWarning = "status-warning"; //    Status.GetStatusColor(0.5f)
    public const string StatusBad = "status-bad"; //            Status.GetStatusColor(0.25f)
    public const string StatusCritical = "status-critical"; //  Status.GetStatusColor(0.0f)

    public const string FontLarge = "font-large";
    public const string FontSmall = "font-small";
    public const string Italic = "italic";
    public const string Monospace = "monospace";

    public const string BorderedWindowPanel = "BorderedWindowPanel";
    public const string AlertWindowHeader = "windowHeaderAlert";
    public const string WindowContentsContainer = "WindowContentsContainer";

    public const string HighDivider = "HighDivider";
    public const string LowDivider = "LowDivider";

    public const string LabelHeading = "LabelHeading";
    public const string LabelHeadingBigger = "LabelHeadingBigger";
    public const string LabelSubHeading = "LabelSubHeading";
    public const string LabelSubText = "LabelSubText";
    public const string LabelKeyText = "LabelKeyText";
    public const string LabelWeak = "LabelWeak"; // replaces `LabelSecondaryColor`
    public const string LabelMonospaceText = "ConsoleText";
    public const string LabelMonospaceHeading = "ConsoleHeading";
    public const string LabelMonospaceSubHeading = "ConsoleSubHeading";

    public const string BackgroundPanel = "BackgroundPanel"; // replaces `AngleRect`
    public const string BackgroundPanelDark = "BackgroundPanelDark"; // replaces `Inset`
    public const string BackgroundPanelOpenLeft = "BackgroundPanelOpenLeft"; // replaces `BackgroundOpenLeft`
    public const string BackgroundPanelOpenRight = "BackgroundPanelOpenRight"; // replaces `BackgroundOpenRight`

    public const string Panel = "Panel";
    public const string PanelDark = "PanelDark";
    public const string PanelDeep = "PanelDeep";
    public const string PanelLight = "PanelLight";
    public const string PanelDropTarget = "PanelDropTarget";
    public const string PanelInsetDark = "PanelInsetDark";
    public const string PanelInsetDeep = "PanelInsetDeep";

    public const string ButtonOpenRight = "OpenRight";
    public const string ButtonOpenLeft = "OpenLeft";
    public const string ButtonOpenBoth = "OpenBoth";
    public const string ButtonSquare = "ButtonSquare";
    public const string ButtonSmall = "ButtonSmall";
    public const string ButtonBig = "ButtonBig";
    public const string RadialMenuButtonSelected = "RadialMenuButtonSelected";
    public const string RadialMenuButtonDisabled = "RadialMenuButtonDisabled";

    public const string CrossButtonRed = "CrossButtonRed";
    public const string RefreshButton = "RefreshButton";
    public const string HelpButton = "HelpButton";

    public const string ItemStatus = "ItemStatus";
    public const string ItemStatusNotHeld = "ItemStatusNotHeld";

    public const string TooltipPanel = "TooltipPanel";
    public const string TooltipTitle = "TooltipTitle";
    public const string TooltipDesc = "TooltipDesc";
}
