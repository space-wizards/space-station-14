namespace Content.Shared.EntityEffects.Context;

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
    int Length { get; set; }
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

    public int Length { get; set; } = Length;

    /// <inheritdoc/>
    public Type StoredType => typeof(T);

    public const string NameField = "name";
    public const string LengthField = "length";
}
