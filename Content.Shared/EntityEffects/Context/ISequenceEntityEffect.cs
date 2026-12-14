namespace Content.Shared.EntityEffects.Context;

// TODO CODEGEN these interfaces should be auto-generated

/// <summary>
/// An interface for entity effects that interact with
/// <see cref="EntityEffectContext"/> by taking in some data.
/// </summary>
public interface IInSequenceEntityEffect
{
    /// <summary>
    /// Gets all input context keys.
    /// </summary>
    IEntityEffectContextKey?[] InKeys { get; }
}

/// <summary>
/// An interface for entity effects that interact with
/// <see cref="EntityEffectContext"/> by outputting some data.
/// </summary>
public interface IOutSequenceEntityEffect
{
    /// <summary>
    /// Gets all output context keys.
    /// </summary>
    IEntityEffectContextKey?[] OutKeys { get; }
}
