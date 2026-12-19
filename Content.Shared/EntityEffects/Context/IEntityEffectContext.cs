using System.Diagnostics.CodeAnalysis;

namespace Content.Shared.EntityEffects.Context;

public interface IEntityEffectContext
{
    /// <summary>
    /// Retrieves an arbitrary piece of data from the context based on a provided key.
    /// </summary>
    /// <param name="key">Key to seach for the variable.</param>
    /// <param name="value">The value we are trying to extract from the context.</param>
    /// <typeparam name="T">The type of <see cref="value"/> that we are trying to retrieve.</typeparam>
    /// <returns>True if <see cref="key"/> has a corresponding value of type <see cref="T"/>.</returns>
    bool TryGetData<T>(EntityEffectContextKey<T>? key, [MaybeNullWhen(false)] out T value);

    /// <summary>
    /// Retrieves an arbitrary variable from the context based of a provided key. Throws an exception if not found.
    /// </summary>
    /// <param name="key">Key to seach for the variable.</param>
    /// <typeparam name="T">The type of value that we are trying to retrieve.</typeparam>
    /// <returns>The value of the target variable from the context.</returns>
    T GetData<T>(EntityEffectContextKey<T> key);

    /// <summary>
    /// Retrieves an arbitrary collection from the context based of a provided key.
    /// </summary>
    /// <param name="key">Key to seach for the memory region with the elements.</param>
    /// <typeparam name="T">The type of values that we are trying to retrieve.</typeparam>
    /// <returns>A slice of the internal array allocated by the collection variable.</returns>
    Memory<T?> GetCollection<T>(EntityEffectCollectionKey<T> key);

    /// <summary>
    /// Sets data into context using provided key.
    /// </summary>
    void SetData<T>(EntityEffectContextKey<T>? key, T? data) where T : notnull;

    /// <summary>
    /// Allocates a collection for a specific collection key
    /// </summary>
    /// <param name="key"></param>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    Memory<T?> AllocateCollection<T>(EntityEffectCollectionKey<T> key);

    /// <summary>
    /// Removes data from the context, if the key exists.
    /// </summary>
    void RemoveData<T>(EntityEffectContextKey<T>? key);
}

/// <summary>
/// A dummy context that does nothing.
/// Used for reducing null checking in effects.
/// </summary>
public sealed class DummyEffectContext : IEntityEffectContext
{
    public static readonly DummyEffectContext Instance = new();

    public bool TryGetData<T>(EntityEffectContextKey<T>? key, [MaybeNullWhen(false)] out T value)
    {
        value = default;
        return false;
    }

    public T GetData<T>(EntityEffectContextKey<T> key)
    {
        throw new InvalidOperationException($"{nameof(EntityEffectContext)} was not initialized, but the current effect requires one to work.");
    }

    public Memory<T?> GetCollection<T>(EntityEffectCollectionKey<T> key)
    {
        throw new InvalidOperationException($"{nameof(EntityEffectContext)} was not initialized, but the current effect requires one to work.");
    }

    public void SetData<T>(EntityEffectContextKey<T>? key, T? data) where T : notnull { }

    public Memory<T?> AllocateCollection<T>(EntityEffectCollectionKey<T> key)
    {
        throw new InvalidOperationException($"{nameof(EntityEffectContext)} was not initialized, but the current effect requires one to work.");
    }

    public void RemoveData<T>(EntityEffectContextKey<T>? key) { }
}
