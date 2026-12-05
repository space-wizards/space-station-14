using System.Numerics;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace Content.Client.UserInterface.Controls;

/// <summary>
/// Displays an integer using a configurable number of seven-segment digits.
/// </summary>
public sealed class SegmentDisplay : Control
{
    private const int MaxDigitCount = 10;
    private const int BlankDigit = -1;
    private const int MinusSign = -2;
    private const float DefaultHeight = 60f;

    private static readonly Color DefaultActiveColor = Color.FromHex("#94DACA");
    private static readonly Color DefaultInactiveColor = Color.FromHex("#46635C");
    private static readonly Color DefaultBackgroundColor = Color.FromHex("#1E272A");

    public const string StylePropertyActiveColor = "activeColor";
    public const string StylePropertyInactiveColor = "inactiveColor";
    public const string StylePropertyBackgroundColor = "backgroundColor";
    public const string StylePropertyDigitAspectRatio = "digitAspectRatio";
    public const string StylePropertyShowBackground = "showBackground";
    public const string StylePropertyShowInactiveSegments = "showInactiveSegments";

    /// <summary>
    /// 7-segment display patterns for digits 0-9.
    /// Each byte is a bitmask where each bit represents a segment:
    ///
    /// Segment layout (bit positions):
    ///   _        0 (top)
    /// 5|_|1    6 (middle)
    /// 4|_|2    3 (bottom)
    ///
    /// So 0b0111111 for '0' means light up all segments except the middle bar.
    /// </summary>
    private static readonly byte[] DigitPatterns =
    [
        0b0111111, // 0
        0b0000110, // 1
        0b1011011, // 2
        0b1001111, // 3
        0b1100110, // 4
        0b1101101, // 5
        0b1111101, // 6
        0b0000111, // 7
        0b1111111, // 8
        0b1101111  // 9
    ];

    private int _value;
    private bool _showLeadingZeroes = true;
    private int _decimalPosition = -1;
    private int _digitCount = 4;

    private byte?[] _bitmaskOverrides = new byte?[4];
    private byte? _globalBitmaskOverride;

    private int[] _cachedDigits = new int[4];

    private readonly Vector2[] _segmentPoints = new Vector2[6];

    /// <summary>
    /// Overrides the active segment color supplied by the stylesheet.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Color? ActiveColor { get; set; }

    /// <summary>
    /// Overrides the inactive segment color supplied by the stylesheet.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Color? InactiveColor { get; set; }

    /// <summary>
    /// Overrides the background color supplied by the stylesheet.
    /// </summary>
    [ViewVariables, PublicAPI]
    public Color? BackgroundColor { get; set; }

    /// <summary>
    /// Overrides the width-to-height ratio of each digit supplied by the stylesheet.
    /// </summary>
    [ViewVariables, PublicAPI]
    public float? DigitAspectRatio
    {
        get;
        set
        {
            if (field.Equals(value))
                return;

            field = value;
            InvalidateMeasure();
        }
    }

    /// <summary>
    /// Whether to draw the display background. Defaults to the stylesheet setting, or true when none is set.
    /// </summary>
    [ViewVariables, PublicAPI]
    public bool? ShowBackground { get; set; }

    /// <summary>
    /// Whether to draw inactive segments. Defaults to the stylesheet setting, or true when none is set.
    /// </summary>
    [ViewVariables, PublicAPI]
    public bool? ShowInactiveSegments { get; set; }

    [ViewVariables, PublicAPI]
    public int Value
    {
        get => _value;
        set
        {
            var newValue = ClampValue(value);

            if (_value == newValue)
                return;

            _value = newValue;
            UpdateDigitsCache();
        }
    }

    /// <summary>
    /// Whether unused positions display zeroes instead of remaining blank.
    /// </summary>
    [ViewVariables, PublicAPI]
    public bool ShowLeadingZeroes
    {
        get => _showLeadingZeroes;
        set
        {
            if (_showLeadingZeroes == value)
                return;

            _showLeadingZeroes = value;
            UpdateDigitsCache();
        }
    }

    [ViewVariables, PublicAPI]
    public bool ShowDecimalPoint { get; set; }

    /// <summary>
    /// Position of decimal point from right (0 to DigitCount-1).
    /// E.g. value=123 with DecimalPosition=1 shows "12.3"
    /// </summary>
    [ViewVariables, PublicAPI]
    public int DecimalPosition
    {
        get => _decimalPosition;
        set => _decimalPosition = Math.Clamp(value, -1, _digitCount - 1);
    }

    /// <summary>
    /// Number of digits to display
    /// </summary>
    [ViewVariables, PublicAPI]
    public int DigitCount
    {
        get => _digitCount;
        set
        {
            var newValue = Math.Clamp(value, 1, MaxDigitCount);
            if (_digitCount == newValue)
                return;

            _digitCount = newValue;

            Array.Resize(ref _bitmaskOverrides, _digitCount);
            Array.Resize(ref _cachedDigits, _digitCount);

            _value = ClampValue(_value);
            UpdateDigitsCache();

            if (_decimalPosition >= _digitCount)
                _decimalPosition = _digitCount - 1;

            InvalidateMeasure();
        }
    }

    /// <summary>
    /// Set a custom bitmask pattern for a specific position.
    /// </summary>
    /// <param name="position">Position from right (0 to DigitCount-1)</param>
    /// <param name="bitmask">7-segment bitmask pattern</param>
    [PublicAPI]
    public void SetBitmaskOverrideAtPosition(int position, byte bitmask)
    {
        if (position < 0 || position >= _digitCount)
            return;

        _bitmaskOverrides[position] = bitmask;
    }

    /// <summary>
    /// Clear a bitmask override at a specific position.
    /// </summary>
    /// <param name="position">Position from right (0 to DigitCount-1)</param>
    [PublicAPI]
    public void ClearBitmaskOverrideAtPosition(int position)
    {
        if (position < 0 || position >= _digitCount)
            return;

        _bitmaskOverrides[position] = null;
    }

    /// <summary>
    /// Set the same bitmask pattern for all digit positions
    /// </summary>
    /// <param name="bitmask">7-segment bitmask pattern</param>
    [PublicAPI]
    public void SetGlobalBitmaskOverride(byte bitmask)
    {
        _globalBitmaskOverride = bitmask;
    }

    /// <summary>
    /// Clear the global bitmask override
    /// </summary>
    [PublicAPI]
    public void ClearGlobalBitmaskOverride()
    {
        _globalBitmaskOverride = null;
    }

    /// <summary>
    /// Clear all bitmask overrides (both position-specific and global)
    /// </summary>
    [PublicAPI]
    public void ClearAllBitmaskOverrides()
    {
        Array.Fill(_bitmaskOverrides, null);
        _globalBitmaskOverride = null;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var activeColor = ActiveColor ?? StylePropertyDefault(StylePropertyActiveColor, DefaultActiveColor);
        var inactiveColor = InactiveColor ?? StylePropertyDefault(StylePropertyInactiveColor, DefaultInactiveColor);
        var backgroundColor = BackgroundColor ?? StylePropertyDefault(StylePropertyBackgroundColor, DefaultBackgroundColor);
        var showBackground = ShowBackground ?? StylePropertyDefault(StylePropertyShowBackground, true);
        var showInactiveSegments = ShowInactiveSegments ?? StylePropertyDefault(StylePropertyShowInactiveSegments, true);

        if (showBackground)
            handle.DrawRect(PixelSizeBox, backgroundColor);

        var digitWidth = (float) PixelWidth / _digitCount;
        var segmentHeight = PixelHeight * 0.9f;
        var segmentWidth = digitWidth * 0.7f;
        var spacing = digitWidth * 0.1f;
        var yOffset = (PixelHeight - segmentHeight) * 0.5f;

        for (var i = 0; i < _digitCount; i++)
        {
            var x = i * digitWidth + spacing;

            var pattern = GetPattern(i);
            DrawSevenSegmentPattern(
                handle,
                pattern,
                x,
                yOffset,
                segmentWidth,
                segmentHeight,
                activeColor,
                inactiveColor,
                showInactiveSegments);

            if (!ShowDecimalPoint || _decimalPosition != _digitCount - 1 - i)
                continue;

            var dpSize = segmentHeight * 0.08f;
            var dpX = x + segmentWidth + spacing * 0.5f;
            var dpY = yOffset + segmentHeight - dpSize;
            handle.DrawRect(new UIBox2(dpX, dpY, dpX + dpSize, dpY + dpSize), activeColor);
        }
    }

    private byte GetPattern(int position)
    {
        var digit = _cachedDigits[position];
        return _bitmaskOverrides[_digitCount - 1 - position]
            ?? _globalBitmaskOverride
            ?? digit switch
            {
                MinusSign => 0b1000000,
                >= 0 and <= 9 => DigitPatterns[digit],
                _ => 0
            };
    }

    private void DrawSevenSegmentPattern(
        DrawingHandleScreen handle,
        byte pattern,
        float x,
        float y,
        float width,
        float height,
        Color activeColor,
        Color inactiveColor,
        bool showInactiveSegments)
    {
        var segmentThickness = height * 0.1f;
        var gap = segmentThickness * 0.01f;

        var verticalSegmentHeight = Math.Max(0f, (height - 3 * segmentThickness - 4 * gap) / 2);

        var effectiveWidth = width * 1.1f;
        var horSegmentWidth = effectiveWidth - segmentThickness * 2;
        var horSegmentX = x + (width - effectiveWidth) / 2 + segmentThickness;

        var leftEdge = x + (width - effectiveWidth) / 2;
        var rightEdge = leftEdge + effectiveWidth - segmentThickness;

        // Extend horizontal segments so their beveled ends meet the vertical segments.
        var extension = segmentThickness * 0.5f;

        DrawSegment(
            handle,
            (pattern & 0b0000001) != 0,
            horSegmentX - extension / 2,
            y,
            horSegmentWidth + extension,
            segmentThickness,
            true,
            activeColor,
            inactiveColor,
            showInactiveSegments);

        var topLeftY = y + segmentThickness + gap;
        DrawSegment(handle,
            (pattern & 0b0100000) != 0,
            leftEdge,
            topLeftY - extension / 2,
            segmentThickness,
            verticalSegmentHeight + extension,
            false,
            activeColor,
            inactiveColor,
            showInactiveSegments);

        DrawSegment(handle,
            (pattern & 0b0000010) != 0,
            rightEdge,
            topLeftY - extension / 2,
            segmentThickness,
            verticalSegmentHeight + extension,
            false,
            activeColor,
            inactiveColor,
            showInactiveSegments);

        var middleY = y + segmentThickness + verticalSegmentHeight + gap;
        DrawSegment(handle,
            (pattern & 0b1000000) != 0,
            horSegmentX - extension / 2,
            middleY,
            horSegmentWidth + extension,
            segmentThickness,
            true,
            activeColor,
            inactiveColor,
            showInactiveSegments);

        var bottomLeftY = middleY + segmentThickness + gap;
        DrawSegment(handle,
            (pattern & 0b0010000) != 0,
            leftEdge,
            bottomLeftY - extension / 2,
            segmentThickness,
            verticalSegmentHeight + extension,
            false,
            activeColor,
            inactiveColor,
            showInactiveSegments);

        DrawSegment(handle,
            (pattern & 0b0000100) != 0,
            rightEdge,
            bottomLeftY - extension / 2,
            segmentThickness,
            verticalSegmentHeight + extension,
            false,
            activeColor,
            inactiveColor,
            showInactiveSegments);

        var bottomY = bottomLeftY + verticalSegmentHeight + gap;
        DrawSegment(handle,
            (pattern & 0b0001000) != 0,
            horSegmentX - extension / 2,
            bottomY,
            horSegmentWidth + extension,
            segmentThickness,
            true,
            activeColor,
            inactiveColor,
            showInactiveSegments);
    }

    private void DrawSegment(
        DrawingHandleScreen handle,
        bool active,
        float x,
        float y,
        float width,
        float height,
        bool horizontal,
        Color activeColor,
        Color inactiveColor,
        bool showInactiveSegments)
    {
        if (!active && !showInactiveSegments)
            return;

        var color = active ? activeColor : inactiveColor;

        if (horizontal)
        {
            var endBevel = height * 0.5f;
            _segmentPoints[0] = new Vector2(x + endBevel, y);
            _segmentPoints[1] = new Vector2(x + width - endBevel, y);
            _segmentPoints[2] = new Vector2(x + width, y + height * 0.5f);
            _segmentPoints[3] = new Vector2(x + width - endBevel, y + height);
            _segmentPoints[4] = new Vector2(x + endBevel, y + height);
            _segmentPoints[5] = new Vector2(x, y + height * 0.5f);
        }
        else
        {
            var endBevel = width * 0.5f;
            _segmentPoints[0] = new Vector2(x + width * 0.5f, y);
            _segmentPoints[1] = new Vector2(x + width, y + endBevel);
            _segmentPoints[2] = new Vector2(x + width, y + height - endBevel);
            _segmentPoints[3] = new Vector2(x + width * 0.5f, y + height);
            _segmentPoints[4] = new Vector2(x, y + height - endBevel);
            _segmentPoints[5] = new Vector2(x, y + endBevel);
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, _segmentPoints, color);
    }

    private void UpdateDigitsCache()
    {
        Array.Fill(_cachedDigits, BlankDigit);

        var value = Math.Abs((long) _value);
        var index = _digitCount - 1;
        do
        {
            _cachedDigits[index--] = (int) (value % 10);
            value /= 10;
        } while (value > 0 && index >= 0);

        if (_value < 0)
        {
            if (_showLeadingZeroes)
            {
                while (index > 0)
                {
                    _cachedDigits[index--] = 0;
                }
            }

            _cachedDigits[index] = MinusSign;
            return;
        }

        if (!_showLeadingZeroes)
            return;

        while (index >= 0)
        {
            _cachedDigits[index--] = 0;
        }
    }

    private static int GetMaximumValue(int digits)
    {
        if (digits <= 0)
            return 0;

        if (digits >= MaxDigitCount)
            return int.MaxValue;

        var maximum = 1;
        for (var i = 0; i < digits; i++)
        {
            maximum *= 10;
        }

        return maximum - 1;
    }

    private int ClampValue(int value)
    {
        var maximum = GetMaximumValue(_digitCount);
        var minimum = -GetMaximumValue(_digitCount - 1);
        return Math.Clamp(value, minimum, maximum);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        var height = float.IsFinite(availableSize.Y) ? availableSize.Y : DefaultHeight;
        var aspectRatio = DigitAspectRatio ?? StylePropertyDefault(StylePropertyDigitAspectRatio, 0.625f);
        if (!float.IsFinite(aspectRatio) || aspectRatio <= 0f)
            aspectRatio = 0.625f;

        var width = height * _digitCount * aspectRatio;

        if (width <= availableSize.X)
            return new Vector2(width, height);

        width = availableSize.X;
        height = width / (_digitCount * aspectRatio);

        return new Vector2(width, height);
    }
}
