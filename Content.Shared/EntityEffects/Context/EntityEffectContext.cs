using System.Diagnostics.CodeAnalysis;
using JetBrains.Annotations;
using Robust.Shared.Utility;

namespace Content.Shared.EntityEffects.Context;

public sealed class EntityEffectContext : IEntityEffectContext
{
    /// <summary>
    /// Gets a shared instance of a context.
    /// </summary>
    public static readonly EntityEffectContext Instance = new();

    private IStorage?[] _storages = new IStorage[4];

    /// <inheritdoc/>
    [PublicAPI]
    public bool TryGetData<T>(EntityEffectContextKey<T> key, [MaybeNullWhen(false)] out T value)
    {
        value = default;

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

/// <summary>
/// Key for <see cref="EntityEffectContext"/>, used to strongly type calls for setting and getting data.
/// </summary>
public interface IEntityEffectContextKey
{
    /// <summary>
    /// The original name of the variable. Used only for parsing.
    /// </summary>
    string VariableName { get; init; }

    /// <summary>
    /// Integer index of a slot which will be used internally.
    /// Should not have collisions with other keys in the same context.
    /// </summary>
    int Index { get; set; }

    /// <summary>
    /// Type of value to store/extract to/from context.
    /// </summary>
    Type StoredType { get; }
}

/// <summary>
/// Key for <see cref="EntityEffectContext"/>, used to strongly type calls
/// for setting and getting data as contiguous <see cref="Memory{T}"/>.
/// </summary>
public interface IEntityEffectCollectionKey : IEntityEffectContextKey
{
    /// <summary>
    /// How many slots to pre-allocate.
    /// The effect should never output more data than this length.
    /// </summary>
    int Length { get; }
}

/// <inheritdoc cref="IEntityEffectContextKey" />
/// <typeparam name="T">Type of value to store/extract to/from context.</typeparam>
[DataRecord]
public partial record EntityEffectContextKey<T>(string VariableName, int Index) : IEntityEffectContextKey
{
    /// <inheritdoc/>
    public int Index { get; set; } = Index;

    /// <inheritdoc/>
    public Type StoredType => typeof(T);
}

/// <inheritdoc cref="IEntityEffectContextKey" />
/// <typeparam name="T">Type of value to store/extract to/from context.</typeparam>
[DataRecord]
public partial record EntityEffectCollectionKey<T>(string VariableName, int Index, int Length) : IEntityEffectCollectionKey
{
    /// <inheritdoc/>
    public int Index { get; set; } = Index;

    /// <inheritdoc/>
    public Type StoredType => typeof(T);

    public const string NameField = "name";
    public const string LengthField = "length";
}
