using System.Numerics;
using Content.Client.UserInterface.Systems.Chat.Widgets;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.Rockhill;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.UserInterface.Screens;

/// <summary>
///     Screens that are considered to be 'in-game'.
/// </summary>
public abstract class InGameScreen : UIScreen
{
    public Action<Vector2>? OnChatResized;

    public abstract ChatBox ChatBox { get; }

    public abstract void SetChatSize(Vector2 size);

    protected static void InstallRockhillDock(LayoutContainer host, LayoutContainer world, MainViewport viewport)
    {
        var rail = new RockhillRail();
        rail.DockTo(host, world, viewport.Viewport);
    }
}
