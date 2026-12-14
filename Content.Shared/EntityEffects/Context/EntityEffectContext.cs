using System.Diagnostics.CodeAnalysis;
using JetBrains.Annotations;
using Robust.Shared.Utility;

namespace Content.Shared.EntityEffects.Context;

public sealed class EntityEffectContext : IEntityEffectContext
{
    public static EntityEffectContext Instance = new();

    // TODO profile and consider using static template + index instead of type dictionary
    private readonly Dictionary<Type, IStorage> _storages = new();

    /// <summary>
    /// Retrieves an arbitrary piece of data from the context based on a provided key.
    /// </summary>
    /// <param name="key">A string key that corresponds to the value we are searching for. </param>
    /// <param name="value">The value we are trying to extract from the context object</param>
    /// <typeparam name="T">The type of <see cref="value"/> that we are trying to retrieve</typeparam>
    /// <returns>If <see cref="key"/> has a corresponding value of type <see cref="T"/></returns>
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

    [PublicAPI]
    public T GetData<T>(EntityEffectContextKey<T> key)
    {
        var storage = EnsureStorage<T>();

        if (key.Index >= storage.Data.Length)
            Extensions.EnsureLength(ref storage.Data, key.Index);

        DebugTools.Assert(storage.Data[key.Index] != null);
        return storage.Data[key.Index] ?? throw new InvalidOperationException();
    }

    [PublicAPI]
    public Memory<T?> GetCollection<T>(EntityEffectCollectionKey<T> key)
    {
        var storage = EnsureStorage<T>();

        if (key.Index >= storage.Data.Length)
            Extensions.EnsureLength(ref storage.Data, key.Index);

        return storage.Data.AsMemory().Slice(key.Index, key.Length);
    }

    /// <summary>
    /// Sets data into context using provided key.
    /// </summary>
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

    [PublicAPI]
    public Memory<T?> AllocateCollection<T>(EntityEffectCollectionKey<T> key)
    {
        var storage = EnsureStorage<T>();

        if (key.Index + key.Length >= storage.Data.Length)
            Extensions.EnsureLength(ref storage.Data, key.Index + key.Length);

        return storage.Data.AsMemory().Slice(key.Index, key.Length);
    }

    /// <summary>
    /// Removes data from the context, if the key exists.
    /// </summary>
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
    [PublicAPI]
    public void Clear()
    {
        foreach (var (_, storage) in _storages)
        {
            storage.Clear();
        }
    }

    private Storage<T> EnsureStorage<T>()
    {
        if (_storages.TryGetValue(typeof(T), out var storage))
            return (Storage<T>) storage;

        var newStorage = new Storage<T>();
        _storages.Add(typeof(T), newStorage);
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
}

public interface IEntityEffectContextKey
{
    string VariableName { get; init; }

    int Index { get; set; }

    Type StoredType { get; }
}

public interface IEntityEffectCollectionKey : IEntityEffectContextKey
{
    int Length { get; }
}

/// <summary>
/// Key for <see cref="EntityEffectContext"/>, used to strongly type calls for setting and getting data.
/// </summary>
/// <typeparam name="T">Type of value to store/extract to/from context.</typeparam>
/// <param name="VariableName">
/// The original name of the variable. Used only for the parser.
/// </param>
/// <param name="Index">
/// Integer value which will be used internally. They should not have collisions, otherwise data will be rewritten.
/// </param>
[DataRecord]
public partial record EntityEffectContextKey<T>(string VariableName, int Index) : IEntityEffectContextKey
{
    public int Index { get; set; } = Index;

    public Type StoredType => typeof(T);
}

/// <summary>
/// Key for <see cref="EntityEffectContext"/>, used to strongly type calls for setting and getting data.
/// </summary>
/// <typeparam name="T">Type of value to store/extract to/from context.</typeparam>
/// <param name="VariableName">
/// The original name of the variable. Used only for the parser.
/// </param>
/// <param name="Index">
/// Integer value which will be used internally. They should not have collisions, otherwise data will be rewritten.
/// </param>
/// <param name="Length">
/// How much slots to pre-allocate.
/// The effect should never output more data than this length.
/// </param>
[DataRecord]
public partial record EntityEffectCollectionKey<T>(string VariableName, int Index, int Length) : IEntityEffectCollectionKey
{
    public int Index { get; set; } = Index;

    public Type StoredType => typeof(T);

    public const string NameField = "name";
    public const string LengthField = "length";
}
