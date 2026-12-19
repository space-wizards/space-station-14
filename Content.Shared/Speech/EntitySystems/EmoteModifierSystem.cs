using Content.Shared.Chat;
using Content.Shared.Inventory;
using Content.Shared.Speech.Components;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Shared.Speech.EntitySystems;

public sealed partial class EmoteModifierSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<EmoteModifierComponent, InventoryRelayedEvent<BeforeEmoteSoundEvent>>(OnEmote);
}
    private void OnEmote(Entity<EmoteModifierComponent> ent, ref InventoryRelayedEvent<BeforeEmoteSoundEvent> args)
    {
        if (ent.Comp.ModifiesEmotes.TryGetValue(args.Args.Emote, out var replacementEmote))
            args.Args.ReplacementEmote = replacementEmote;
    }
}
