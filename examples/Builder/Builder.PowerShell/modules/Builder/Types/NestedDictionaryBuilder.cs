namespace Builder.PowerShell;

/// <summary>
/// The entries of a dictionary whose values have a builder: values, and builders that it builds when the parent builds.
/// The last entry of a key wins, whatever its kind.
/// </summary>
public class DictionaryBuilder<TKey, TValue, TValueBuilder>
    where TKey : notnull
    where TValue : notnull
    where TValueBuilder : AbstractBuilder<TValue>, new()
{
    private readonly Dictionary<TKey, TValue> _values = new();
    private readonly Dictionary<TKey, TValueBuilder> _builders = new();

    // BUILDER:OP-NESTED-DICTIONARY-WITH
    public DictionaryBuilder<TKey, TValue, TValueBuilder> With(TKey key, TValue value)
    {
        _builders.Remove(key);
        _values[key] = value;
        return this;
    }

    // BUILDER:OP-NESTED-DICTIONARY-WITH-CONFIGURED
    public DictionaryBuilder<TKey, TValue, TValueBuilder> With(TKey key, Func<TValueBuilder, TValueBuilder> configure)
    {
        _values.Remove(key);
        _builders[key] = configure(new TValueBuilder());
        return this;
    }

    // BUILDER:OP-NESTED-DICTIONARY-WITH-BUILDER
    public DictionaryBuilder<TKey, TValue, TValueBuilder> With(TKey key, TValueBuilder builder)
    {
        _values.Remove(key);
        _builders[key] = builder;
        return this;
    }

    // BUILDER:OP-NESTED-DICTIONARY-BUILD
    public async Task<Dictionary<TKey, TValue>> BuildAsync(VisitedObjects visitedObjects, CancellationToken cancellationToken = default)
    {
        var dict = new Dictionary<TKey, TValue>(_values);
        foreach (var kvp in _builders)
        {
            var result = await kvp.Value.BuildAsync(visitedObjects, cancellationToken).ConfigureAwait(false);
            dict[kvp.Key] = result.ValueOrThrow().Resolved();
        }
        return dict;
    }
}
