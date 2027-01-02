using System.Linq;
using Content.Shared.Body;
using Content.Shared.StatusIcon.Components;
using Content.Shared.Zombies.Components;
using Content.Shared.Zombies.Systems;
using Robust.Client.GameObjects;

namespace Content.Client.Zombies.Systems;

/// <summary>
/// Handles visual stuff for zombies and initial infected, such as icons.
/// </summary>
public sealed partial class ZombieSystem : SharedZombieSystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    [SubscribeLocalEvent]
    private void GetZombieIcon(Entity<ZombieComponent> ent, ref GetStatusIconsEvent args)
    {
        var iconPrototype = ProtoMan.Index(ent.Comp.StatusIcon);
        args.StatusIcons.Add(iconPrototype);
    }

    [SubscribeLocalEvent]
    private void GetInitialInfectedIcon(Entity<InitialInfectedComponent> ent, ref GetStatusIconsEvent args)
    {
        if (HasComp<ZombieComponent>(ent))
            return;

        var iconPrototype = ProtoMan.Index(ent.Comp.StatusIcon);
        args.StatusIcons.Add(iconPrototype);
    }

    [SubscribeLocalEvent]
    private void OnStartup(EntityUid uid, ZombieComponent component, ComponentStartup args)
    {
        if (HasComp<VisualBodyComponent>(uid))
            return;

        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        for (var i = 0; i < sprite.AllLayers.Count(); i++)
        {
            _sprite.LayerSetColor((uid, sprite), i, component.SkinColor);
        }
    }
}
