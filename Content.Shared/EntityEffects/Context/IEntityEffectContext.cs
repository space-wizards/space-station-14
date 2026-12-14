using System.Diagnostics.CodeAnalysis;

namespace Content.Shared.EntityEffects.Context;

public interface IEntityEffectContext
{
    /// <summary>
    /// Retrieves an arbitrary piece of data from the context based on a provided key.
    /// </summary>
    /// <param name="key">A string key that corresponds to the value we are searching for. </param>
    /// <param name="value">The value we are trying to extract from the context object</param>
    /// <typeparam name="T">The type of <see cref="value"/> that we are trying to retrieve</typeparam>
    /// <returns>If <see cref="key"/> has a corresponding value of type <see cref="T"/></returns>
    bool TryGetData<T>(EntityEffectContextKey<T> key, [MaybeNullWhen(false)] out T value);

    T GetData<T>(EntityEffectContextKey<T> key);

    Memory<T?> GetCollection<T>(EntityEffectCollectionKey<T> key);

    /// <summary>
    /// Sets data into context using provided key.
    /// </summary>
    void SetData<T>(EntityEffectContextKey<T>? key, T? data) where T : notnull;

    Memory<T?> AllocateCollection<T>(EntityEffectCollectionKey<T> key);

    /// <summary>
    /// Removes data from the context, if the key exists.
    /// </summary>
    void RemoveData<T>(EntityEffectContextKey<T>? key);

    /// <summary>
    /// Clears all data from this context.
    /// </summary>
    void Clear();
}

/// <summary>
/// A dummy context that does nothing.
/// Used for reducing null checking in effects.
/// </summary>
public sealed class DummyEffectContext : IEntityEffectContext
{
    public static DummyEffectContext Instance = new();

    public bool TryGetData<T>(EntityEffectContextKey<T> key, [MaybeNullWhen(false)] out T value)
    {
        value = default;
        return false;
    }

    public T GetData<T>(EntityEffectContextKey<T> key)
    {
        throw new NotSupportedException();
    }

    public Memory<T?> GetCollection<T>(EntityEffectCollectionKey<T> key)
    {
        return Array.Empty<T?>();
    }

    public void SetData<T>(EntityEffectContextKey<T>? key, T? data) where T : notnull
    {
    }

    public Memory<T?> AllocateCollection<T>(EntityEffectCollectionKey<T> key)
    {
        return Array.Empty<T?>();
    }

    public void RemoveData<T>(EntityEffectContextKey<T>? key)
    {
    }

    public void Clear()
    {
    }
}
