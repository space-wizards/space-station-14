using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Graphics;

namespace Content.Client.UserInterface.Systems.Rockhill;

/// <summary>Dark seam-matched matte for the height outside the original, unscaled-aspect dock artwork.</summary>
public sealed class RockhillDockBacking : Control
{
    private const int ArtWidth = 160;
    private const int ArtHeight = 480;
    private static readonly Color Matte = Color.Black;
    private static readonly Color Ambient = Color.FromHex("#09100B");

    private readonly TextureRect _artwork;
    // A managed vertex buffer keeps the content IL verifiable. Do not use stackalloc in sandboxed content.
    private readonly DrawVertexUV2DColor[] _vertices = new DrawVertexUV2DColor[4];

    public RockhillDockBacking(TextureRect artwork)
    {
        _artwork = artwork;
        MouseFilter = MouseFilterMode.Ignore;
        Visible = false;
        RectClipContent = true;
    }

    public static (float UpperEnd, float LowerStart) PaddingBounds(float dockHeight, float artworkY, float artworkHeight) =>
        (Math.Clamp(artworkY, 0f, dockHeight), Math.Clamp(artworkY + artworkHeight, 0f, dockHeight));

    public static float FooterFadeHeight(float availableHeight, float artworkWidth) =>
        MathF.Max(0f, MathF.Min(availableHeight, artworkWidth / ArtWidth * 12f));

    protected override void Draw(DrawingHandleScreen handle)
    {
        handle.DrawRect(PixelSizeBox, Matte);
        if (!_artwork.VisibleInTree || _artwork.Texture is not {} art ||
            art.Width != ArtWidth || art.Height != ArtHeight || _artwork.PixelWidth <= 0)
            return;

        var relative = _artwork.GlobalPixelPosition - GlobalPixelPosition;
        var artworkBottom = relative.Y + _artwork.PixelHeight;
        var (upperEnd, lowerStart) = PaddingBounds(PixelHeight, relative.Y, _artwork.PixelHeight);
        PaintGradient(handle, 0f, upperEnd, Ambient, Matte);
        PaintGradient(handle, lowerStart, PixelHeight, Matte, Ambient);

        // The top of this artwork is a finished crown, so nothing gets drawn over or extended from it.
        // Only the footer's shafts already run off its edge. Sample that exact terminal scanline, in
        // the same X coordinates, and fade away just the shafts: never duplicate the central crest.
        if (artworkBottom < 0 || artworkBottom >= PixelHeight)
            return;

        var width = (float) _artwork.PixelWidth;
        var scale = width / ArtWidth;
        var fade = FooterFadeHeight(PixelHeight - artworkBottom, width);
        DrawTerminalShaft(handle, art, relative.X, artworkBottom, scale, fade, 9, 32);
        DrawTerminalShaft(handle, art, relative.X, artworkBottom, scale, fade, 128, 152);
    }

    private void PaintGradient(DrawingHandleScreen handle, float top, float bottom, Color topColor, Color bottomColor)
    {
        if (bottom <= top)
            return;

        var start = Color.FromSrgb(topColor * handle.Modulate);
        var end = Color.FromSrgb(bottomColor * handle.Modulate);
        _vertices[0] = new DrawVertexUV2DColor(new Vector2(0, top), start);
        _vertices[1] = new DrawVertexUV2DColor(new Vector2(PixelWidth, top), start);
        _vertices[2] = new DrawVertexUV2DColor(new Vector2(0, bottom), end);
        _vertices[3] = new DrawVertexUV2DColor(new Vector2(PixelWidth, bottom), end);
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, Texture.White, _vertices);
    }

    private void DrawTerminalShaft(DrawingHandleScreen handle, Texture art, float x, float y,
        float scale, float height, int left, int right)
    {
        if (height <= 0)
            return;

        var startX = x + left * scale;
        var endX = x + right * scale;
        var v = 0.5f / ArtHeight; // Bottom scanline in Clyde texture coordinates.
        var uvLeft = new Vector2((float) left / ArtWidth, v);
        var uvRight = new Vector2((float) right / ArtWidth, v);
        var opaque = Color.FromSrgb(Color.White * handle.Modulate);
        var transparent = opaque.WithAlpha(0f);
        _vertices[0] = new DrawVertexUV2DColor(new Vector2(startX, y), uvLeft, opaque);
        _vertices[1] = new DrawVertexUV2DColor(new Vector2(endX, y), uvRight, opaque);
        _vertices[2] = new DrawVertexUV2DColor(new Vector2(startX, y + height), uvLeft, transparent);
        _vertices[3] = new DrawVertexUV2DColor(new Vector2(endX, y + height), uvRight, transparent);
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, art, _vertices);
    }
}
