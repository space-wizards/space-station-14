using System.Numerics;
using System.Text;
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
    private static readonly Color DefaultActiveSegmentsColor = Color.FromHex("#4ADE80");
    private static readonly Color DefaultInactiveSegmentsColor = Color.FromHex("#22312C");

    public const string StylePropertyActiveSegmentsColor = "activeSegmentsColor";
    public const string StylePropertyInactiveSegmentsColor = "inactiveSegmentsColor";
    public const string StyleClassFourteenSegment = "SegmentDisplayFourteenSegment";

    private string? _cachedInactiveSourceText;
    private string? _cachedInactiveText;
    private bool _cachedFourteenSegment;

    /// <summary>
    /// Overrides the text color supplied by the stylesheet.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Color? ActiveSegmentsColor { get; set; }

    /// <summary>
    /// Overrides the color used for unlit segments behind letters and digits.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Color? InactiveSegmentsColor { get; set; }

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

        var textColor = ActiveSegmentsColor ?? StylePropertyDefault(StylePropertyActiveSegmentsColor, DefaultActiveSegmentsColor);
        var inactiveSegmentsColor = InactiveSegmentsColor ?? StylePropertyDefault(StylePropertyInactiveSegmentsColor, DefaultInactiveSegmentsColor);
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

        var inactiveText = GetInactiveSegmentsText(Text!, HasStyleClass(StyleClassFourteenSegment));
        if (inactiveText != null)
            handle.DrawString(font, position, inactiveText, scale, inactiveSegmentsColor);

        handle.DrawString(font, position, text, scale, textColor);
    }

    private string? GetInactiveSegmentsText(string text, bool fourteenSegment)
    {
        if (text == _cachedInactiveSourceText && fourteenSegment == _cachedFourteenSegment)
            return _cachedInactiveText;

        _cachedInactiveSourceText = text;
        _cachedFourteenSegment = fourteenSegment;

        var allSegmentsCharacter = fourteenSegment ? '~' : '8';
        var builder = new StringBuilder(text.Length);
        var hasDisplayCharacters = false;

        foreach (var character in text)
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(allSegmentsCharacter);
                hasDisplayCharacters = true;
            }
            else
            {
                builder.Append(character);
            }
        }

        _cachedInactiveText = hasDisplayCharacters ? builder.ToString() : null;
        return _cachedInactiveText;
    }
}
