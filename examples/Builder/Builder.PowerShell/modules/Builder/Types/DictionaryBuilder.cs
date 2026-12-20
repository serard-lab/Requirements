namespace Builder.PowerShell;

/// <summary>The entries of a dictionary, which a generated builder takes from a configuration.</summary>
public class DictionaryBuilder<TKey, TValue> where TKey : notnull
{
    private readonly Dictionary<TKey, TValue> _dict = new();

    // BUILDER:OP-DICTIONARY-WITH
    public DictionaryBuilder<TKey, TValue> With(TKey key, TValue value)
    {
        _dict[key] = value;
        return this;
    }

    // BUILDER:OP-DICTIONARY-BUILD
    public Dictionary<TKey, TValue> Build() => _dict;
}
