using System.Diagnostics.CodeAnalysis;
using JetBrains.Annotations;
using Robust.Shared.Utility;

namespace Content.Shared.EntityEffects.Context;

public sealed class EntityEffectContext : IEntityEffectContext
{
    private IStorage?[] _storages = new IStorage[4];

    private static readonly Queue<EntityEffectContext> Pool = new(4);

    /// <summary>
    /// Gets a pooled instance of a context.
    /// </summary>
    /// <remarks>
    /// Always call <see cref="ReturnContext"/> method in a try-finally block!
    /// </remarks>
    public static EntityEffectContext GetContext()
    {
        return Pool.TryDequeue(out var context) ? context : new EntityEffectContext();
    }

    /// <summary>
    /// Clears and returns a context back to the internal pool.
    /// </summary>
    public static void ReturnContext(EntityEffectContext context)
    {
        context.Clear();
        Pool.Enqueue(context);
    }

    /// <inheritdoc/>
    [PublicAPI]
    public bool TryGetData<T>(EntityEffectContextKey<T>? key, [MaybeNullWhen(false)] out T value)
    {
        value = default;
        if (key == null)
            return false;

        var storage = EnsureStorage<T>();

        if (key.Index >= storage.Data.Length)
            Extensions.EnsureLength(ref storage.Data, key.Index);

        value = storage.Data[key.Index];
        return value != null;
    }

    /// <inheritdoc/>
    [PublicAPI]
    public T GetData<T>(EntityEffectContextKey<T> key)
    {
        var storage = EnsureStorage<T>();

        if (key.Index >= storage.Data.Length)
            Extensions.EnsureLength(ref storage.Data, key.Index);

        return storage.Data[key.Index] ?? throw new InvalidOperationException($"Tried to get {nameof(EntityEffectContext)} data that was not assigned.");
    }

    /// <inheritdoc/>
    [PublicAPI]
    public Memory<T?> GetCollection<T>(EntityEffectCollectionKey<T> key)
    {
        var storage = EnsureStorage<T>();

        if (key.Index >= storage.Data.Length)
            Extensions.EnsureLength(ref storage.Data, key.Index);

        return storage.Data.AsMemory().Slice(key.Index, key.Length);
    }

    /// <inheritdoc/>
    [PublicAPI]
    public void SetData<T>(EntityEffectContextKey<T>? key, T? data) where T : notnull
    {
        if (key == null)
            return;

        var storage = EnsureStorage<T>();

        if (key.Index >= storage.Data.Length)
            Extensions.EnsureLength(ref storage.Data, key.Index);

        storage.Data[key.Index] = data;
    }

    /// <inheritdoc/>
    [PublicAPI]
    public Memory<T?> AllocateCollection<T>(EntityEffectCollectionKey<T> key)
    {
        var storage = EnsureStorage<T>();

        if (key.Index + key.Length >= storage.Data.Length)
            Extensions.EnsureLength(ref storage.Data, key.Index + key.Length);

        return storage.Data.AsMemory().Slice(key.Index, key.Length);
    }

    /// <inheritdoc/>
    [PublicAPI]
    public void RemoveData<T>(EntityEffectContextKey<T>? key)
    {
        if (key == null)
            return;

        var storage = EnsureStorage<T>();

        if (key.Index >= storage.Data.Length)
            Extensions.EnsureLength(ref storage.Data, key.Index);

        storage.Data[key.Index] = default;
    }

    /// <summary>
    /// Clears all data from this context.
    /// </summary>
    /// <remarks>
    /// Do not call this when the context is used in an entity effect, or this will break things!
    /// </remarks>
    [PublicAPI]
    public void Clear()
    {
        foreach (var storage in _storages)
        {
            storage?.Clear();
        }
    }

    // The micro optimizations below exist just because I'm the biggest Dictionary hater.

    private Storage<T> EnsureStorage<T>()
    {
        var storageIndex = StorageIdx<T>.EnsureIndex();

        if (storageIndex >= _storages.Length)
            Extensions.EnsureLength(ref _storages, storageIndex);

        var storage = _storages[storageIndex];
        if (storage != null)
            return (Storage<T>) storage;

        var newStorage = new Storage<T>();
        _storages[storageIndex] = newStorage;
        return newStorage;
    }

    private interface IStorage
    {
        void Clear();
    }

    private sealed class Storage<T> : IStorage
    {
        public T?[] Data = [];

        public void Clear()
        {
            for (int i = 0; i < Data.Length; i++)
            {
                Data[i] = default;
            }
        }
    }

    // ReSharper disable once UnusedTypeParameter
    private static class StorageIdx<T>
    {
        // ReSharper disable once StaticMemberInGenericType
        private static int _index = -1;

        public static int EnsureIndex()
        {
            if (_index == -1)
                _index = StorageIdx.LastIndex++;

            return _index;
        }
    }

    private static class StorageIdx
    {
        public static int LastIndex;
    }
}
