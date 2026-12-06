using System.Numerics;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.UserInterface.Controls;

/// <summary>
/// Renders text in a digital font, with optional background text behind it.
/// </summary>
public sealed class SegmentDisplay : Control
{
    public const string StylePropertyActiveSegmentsColor = "activeSegmentsColor";
    public const string StylePropertyInactiveSegmentsColor = "inactiveSegmentsColor";
    public const string StyleClassFourteenSegment = "SegmentDisplayFourteenSegment";

    /// <summary>
    /// Color for lit segments, overriding the stylesheet value.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Color? ActiveSegmentsColor { get; set; }

    /// <summary>
    /// Color for the background text, overriding the stylesheet value.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Color? InactiveSegmentsColor { get; set; }

    /// <summary>
    /// Font used to render the display, in place of the stylesheet font.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Font? FontOverride { get; set; }

    /// <summary>
    /// Text rendered with lit segments.
    /// </summary>
    [ViewVariables, PublicAPI]
    public string? Text { get; set; }

    /// <summary>
    /// Text drawn behind <see cref="Text"/>. The string is rendered as written; an empty string hides the background.
    /// </summary>
    [ViewVariables, PublicAPI]
    public string InactiveText { get; set; } = string.Empty;

    protected override void Draw(DrawingHandleScreen handle)
    {
        var textColor = ActiveSegmentsColor ?? StylePropertyDefault(StylePropertyActiveSegmentsColor, Color.Transparent);
        var inactiveSegmentsColor = InactiveSegmentsColor ?? StylePropertyDefault(StylePropertyInactiveSegmentsColor, Color.Transparent);
        var font = FontOverride ?? StylePropertyDefault(Label.StylePropertyFont, UserInterfaceManager.ThemeDefaults.LabelFont);
        var inactiveText = InactiveText;

        if (!string.IsNullOrEmpty(inactiveText))
        {
            var inactiveDimensions = handle.GetDimensions(font, inactiveText, 1f);
            var inactivePosition = new Vector2((PixelWidth - inactiveDimensions.X) * 0.5f, (PixelHeight - inactiveDimensions.Y) * 0.5f);
            handle.DrawString(font, inactivePosition, inactiveText, 1f, inactiveSegmentsColor);
        }

        var text = Text;
        if (string.IsNullOrEmpty(text))
            return;

        var textSpan = text.AsSpan();
        var dimensions = handle.GetDimensions(font, textSpan, 1f);
        var position = new Vector2((PixelWidth - dimensions.X) * 0.5f, (PixelHeight - dimensions.Y) * 0.5f);
        handle.DrawString(font, position, textSpan, 1f, textColor);
    }
}
