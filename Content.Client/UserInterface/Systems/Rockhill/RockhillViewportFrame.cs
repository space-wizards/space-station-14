using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace Content.Client.UserInterface.Systems.Rockhill;

/// <summary>Paint-only inner edge for the Rockhill viewport: no layout or input participation.</summary>
public sealed class RockhillViewportFrame : Control
{
    public RockhillViewportFrame()
    {
        MouseFilter = MouseFilterMode.Ignore;
        Visible = false;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var pixel = MathF.Max(1f, UIScale);
        if (PixelWidth < pixel * 4 || PixelHeight < pixel * 4)
            return;

        DrawEdge(handle, 0, pixel, Color.FromHex("#101B15"));
        DrawEdge(handle, pixel, pixel, Color.FromHex("#334538"));
    }

    private void DrawEdge(DrawingHandleScreen handle, float margin, float thickness, Color color)
    {
        var right = PixelWidth - margin;
        var bottom = PixelHeight - margin;
        handle.DrawRect(new UIBox2(margin, margin, right, margin + thickness), color);
        handle.DrawRect(new UIBox2(margin, bottom - thickness, right, bottom), color);
        handle.DrawRect(new UIBox2(margin, margin, margin + thickness, bottom), color);
        handle.DrawRect(new UIBox2(right - thickness, margin, right, bottom), color);
    }
}
