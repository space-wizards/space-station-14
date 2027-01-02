using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Client.IconSmoothing;

[ImplicitDataDefinitionForInheritors]
public partial interface ISpriteSmoothState
{
    /// <summary>
    /// The Base string that we use to build the desired sprite state.
    /// </summary>
    string Base { get; set; }

    /// <summary>
    /// List of keys that this sprite state smooths with.
    /// </summary>
    HashSet<string> Mask { get; protected set;  }

    /// <summary>
    /// They key used for getting sprite states from <see cref="SpriteComponent"/>
    /// Should be given a default, and only needs to be edited if multiple states exist.
    /// </summary>
    string LayerKey { get; protected set; }

    /// <summary>
    /// Index override for our icon smooth layers. If null, layers will appear on top.
    /// </summary>
    int? Index { get; protected set;  }

    ProtoId<ShaderPrototype>? Shader { get; protected set;  }

    /// <summary>
    /// Sets up the layers for this state.
    /// Do not call this directly.
    /// </summary>
    void InitializeStates(Entity<SpriteComponent> entity, SpriteSystem sprite);

    /// <summary>
    /// Initializes this state for the attached entity.
    /// </summary>
    /// <param name="entity">Entity we're initializing the states of</param>
    /// <param name="sprite">SpriteSystem</param>
    void Initialize(Entity<SpriteComponent> entity, SpriteSystem sprite)
    {
        InitializeStates(entity, sprite);

        if (Shader != null)
            entity.Comp.LayerSetShader(LayerKey, Shader);
    }

    /// <summary>
    /// Gets the states our layers should have.
    /// </summary>
    IEnumerable<SpriteLayer> EnumerateStates(HashSet<string>?[] layers, Direction facing, Entity<SpriteComponent> entity, SpriteSystem sprite);
}

/// <summary>
/// A simple tuple that indicates a key and a state for a sprite layer.
/// TODO: Move this to engine, and allow for enums for keys instead of just strings! :)
/// </summary>
/// <param name="Key">Layer key</param>
/// <param name="State">Layer state</param>
public record struct SpriteLayer(string Key, string State);
