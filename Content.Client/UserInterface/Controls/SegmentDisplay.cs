using System.Diagnostics;
using System.Numerics;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client.UserInterface.Controls;

/// <summary>
/// Renders text in a digital font, with optional background text behind it.
/// </summary>
public sealed class SegmentDisplay : Control
{
    public const string StylePropertyFontSize= "font-size";
    public const string StylePropertyInactiveSegmentsColor = "inactive-segments-color";
    public const string StyleClassFourteenSegment = "SegmentDisplayFourteenSegment";

    private const int DefaultFontSize = 34;

    private Font? _font;
    private FontResource? _fontResource;

    /// <summary>
    /// Color for lit segments, overriding the stylesheet value.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Color? ActiveSegmentsColorOverride
    {
        get;
        set
        {
            field = value;
            ActualActiveSegmentsColor = value ?? StylePropertyDefault(Label.StylePropertyFontColor, Color.White);
        }
    }

    /// <summary>
    /// Actual color for lit segments.
    /// </summary>
    public Color? ActualActiveSegmentsColor{ get; private set; }

    /// <summary>
    /// Color for the background text, overriding the stylesheet value.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Color? InactiveSegmentsColorOverride
    {
        get;
        set
        {
            field = value;
            ActualInactiveSegmentsColor = value ?? StylePropertyDefault(StylePropertyInactiveSegmentsColor, Color.Transparent);
        }
    }

    /// <summary>
    /// Actual color for the background text.
    /// </summary>
    public Color? ActualInactiveSegmentsColor{ get; private set; }

    /// <summary>
    /// Font used to render the display, in place of the stylesheet font.
    /// </summary>
    [ViewVariables, PublicAPI]
    public int? FontSizeOverride
    {
        get;
        set
        {
            field = value;
            ActualFontSize = value ?? StylePropertyDefault(StylePropertyFontSize, DefaultFontSize);
        }
    }

    /// <summary>
    /// Actual font size to be used for rendering text.
    /// </summary>
    public int ActualFontSize
    {
        get;
        private set
        {
            if(field == value)
                return;

            field = value;
            if (_fontResource == null)
            {
                DebugTools.Assert(false, "Cannot process font setting without font resource set properly.");
            }

            _font = new VectorFont(_fontResource, ActualFontSize);
        }
    }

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

    /// <inheritdoc/>
    protected override void StylePropertiesChanged()
    {
        base.StylePropertiesChanged();

        ActualActiveSegmentsColor = ActiveSegmentsColorOverride ?? StylePropertyDefault(Label.StylePropertyFontColor, Color.White);
        ActualInactiveSegmentsColor = InactiveSegmentsColorOverride ?? StylePropertyDefault(StylePropertyInactiveSegmentsColor, Color.Transparent);

        if (!TryGetStyleProperty<FontResource>(Label.StylePropertyFont, out var fontResource))
        {
            Log.Error(
                nameof(SegmentDisplay) +
                "is supposed to use specific font, but expected font resource was not provided by styles. "
                + $"Was expected under name '{Label.StylePropertyFont}."
            );
            return;
        }

        _fontResource = fontResource;
        ActualFontSize = FontSizeOverride ?? StylePropertyDefault(StylePropertyFontSize, DefaultFontSize);
    }

    /// <inheritdoc/>
    protected override void Draw(DrawingHandleScreen handle)
    {
        if(_font == null || !ActualActiveSegmentsColor.HasValue)
            return;

        var uiScale = UIScale;
        var inactiveText = InactiveText;
        var text = Text;

        if (!string.IsNullOrEmpty(inactiveText) && ActualInactiveSegmentsColor.HasValue)
        {
            DrawText(handle, _font, inactiveText, uiScale, ActualInactiveSegmentsColor.Value);
        }

        if (string.IsNullOrEmpty(text))
            return;

        DrawText(handle, _font, text, uiScale, ActualActiveSegmentsColor.Value);
    }

    private void DrawText(DrawingHandleScreen handle, Font font, string text, float uiScale, Color textColor)
    {
        var textSpan = text.AsSpan();
        var dimensions = handle.GetDimensions(font, textSpan, uiScale);
        var position = new Vector2((PixelWidth - dimensions.X) * 0.5f, (PixelHeight - dimensions.Y) * 0.5f);
        handle.DrawString(font, position, textSpan, uiScale, textColor);
    }
}
