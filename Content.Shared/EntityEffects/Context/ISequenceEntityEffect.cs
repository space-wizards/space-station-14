namespace Content.Shared.EntityEffects.Context;

// TODO CODEGEN these interfaces should be auto-generated
// Currently because they're not, the keys are force to be reference types,
// and boilerplate code is required to get them.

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
