using System.Numerics;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.UserInterface.Controls;

/// <summary>
/// Displays text using a digital font.
/// </summary>
public sealed class SegmentDisplay : Control
{
    private static readonly Color DefaultTextColor = Color.FromHex("#94DACA");

    public const string StylePropertyTextColor = "textColor";
    public const string StyleClassFourteenSegment = "SegmentDisplayFourteenSegment";

    /// <summary>
    /// Overrides the text color supplied by the stylesheet.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Color? TextColor { get; set; }

    /// <summary>
    /// Overrides the display font supplied by the stylesheet.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Font? FontOverride { get; set; }

    /// <summary>
    /// Text to display.
    /// </summary>
    [ViewVariables, PublicAPI]
    public string? Text { get; set; }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var textColor = TextColor ?? StylePropertyDefault(StylePropertyTextColor, DefaultTextColor);
        var font = FontOverride ?? StylePropertyDefault(Label.StylePropertyFont, UserInterfaceManager.ThemeDefaults.LabelFont);
        var text = Text.AsSpan();

        if (text.Length == 0)
            return;

        var dimensions = handle.GetDimensions(font, text, 1f);
        if (dimensions.X <= 0f || dimensions.Y <= 0f)
            return;

        var scale = Math.Min(PixelWidth / dimensions.X, PixelHeight / dimensions.Y);
        if (!float.IsFinite(scale) || scale <= 0f)
            return;

        dimensions = handle.GetDimensions(font, text, scale);
        var position = new Vector2((PixelWidth - dimensions.X) * 0.5f, (PixelHeight - dimensions.Y) * 0.5f);

        handle.DrawString(font, position, text, scale, textColor);
    }
}
