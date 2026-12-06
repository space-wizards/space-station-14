using System.Numerics;
using System.Text;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.UserInterface.Controls;

/// <summary>
/// Renders text in a digital font, with an optional row of unlit segments behind it.
/// </summary>
public sealed class SegmentDisplay : Control
{
    public const string StylePropertyActiveSegmentsColor = "activeSegmentsColor";
    public const string StylePropertyInactiveSegmentsColor = "inactiveSegmentsColor";
    public const string StyleClassFourteenSegment = "SegmentDisplayFourteenSegment";

    private string? _cachedInactiveSourceText;
    private string? _cachedInactiveTextInput;
    private string? _cachedInactiveText;
    private bool _cachedFourteenSegment;

    /// <summary>
    /// Color for lit segments, overriding the stylesheet value.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Color? ActiveSegmentsColor { get; set; }

    /// <summary>
    /// Color for the unlit segments behind the text, overriding the stylesheet value.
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
    /// Text used to draw unlit segments behind <see cref="Text"/>. Alphanumeric characters become full-segment glyphs,
    /// while punctuation stays as written. If empty, <see cref="Text"/> is used.
    /// </summary>
    [ViewVariables, PublicAPI]
    public string InactiveText { get; set; } = string.Empty;

    protected override void Draw(DrawingHandleScreen handle)
    {
        var textColor = ActiveSegmentsColor ?? StylePropertyDefault(StylePropertyActiveSegmentsColor, Color.Transparent);
        var inactiveSegmentsColor = InactiveSegmentsColor ?? StylePropertyDefault(StylePropertyInactiveSegmentsColor, Color.Transparent);
        var font = FontOverride ?? StylePropertyDefault(Label.StylePropertyFont, UserInterfaceManager.ThemeDefaults.LabelFont);
        var sourceText = Text ?? string.Empty;
        var text = sourceText.AsSpan();
        var inactiveText = GetInactiveSegmentsText(sourceText, HasStyleClass(StyleClassFourteenSegment));
        var dimensions = handle.GetDimensions(font, text, 1f);
        if (inactiveText != null)
            dimensions = Vector2.Max(dimensions, handle.GetDimensions(font, inactiveText, 1f));

        if (dimensions.X <= 0f || dimensions.Y <= 0f)
            return;

        var scale = Math.Min(PixelWidth / dimensions.X, PixelHeight / dimensions.Y);
        if (!float.IsFinite(scale) || scale <= 0f)
            return;

        if (inactiveText != null)
        {
            var inactiveDimensions = handle.GetDimensions(font, inactiveText, scale);
            var inactivePosition = new Vector2((PixelWidth - inactiveDimensions.X) * 0.5f, (PixelHeight - inactiveDimensions.Y) * 0.5f);
            handle.DrawString(font, inactivePosition, inactiveText, scale, inactiveSegmentsColor);
        }

        if (text.IsEmpty)
            return;

        dimensions = handle.GetDimensions(font, text, scale);
        var position = new Vector2((PixelWidth - dimensions.X) * 0.5f, (PixelHeight - dimensions.Y) * 0.5f);
        handle.DrawString(font, position, text, scale, textColor);
    }

    private string? GetInactiveSegmentsText(string text, bool fourteenSegment)
    {
        if (text == _cachedInactiveSourceText && InactiveText == _cachedInactiveTextInput && fourteenSegment == _cachedFourteenSegment)
            return _cachedInactiveText;

        _cachedInactiveSourceText = text;
        _cachedInactiveTextInput = InactiveText;
        _cachedFourteenSegment = fourteenSegment;
        _cachedInactiveText = CreateInactiveSegmentsText(text, InactiveText, fourteenSegment);
        return _cachedInactiveText;
    }

    private static string? CreateInactiveSegmentsText(string text, string inactiveTextFormat, bool fourteenSegment)
    {
        var sourceText = string.IsNullOrEmpty(inactiveTextFormat) ? text : inactiveTextFormat;
        if (sourceText.Length == 0)
            return null;

        var allSegmentsCharacter = fourteenSegment ? '~' : '8';
        var builder = new StringBuilder(sourceText.Length);

        foreach (var character in sourceText)
        {
            builder.Append(char.IsLetterOrDigit(character) ? allSegmentsCharacter : character);
        }

        return builder.ToString();
    }
}
