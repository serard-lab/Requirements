namespace Library.PowerShell;

public class Index<TKey> : Dictionary<TKey, IEnumerable<string>> where TKey : notnull
{
    public Index() => throw new NotImplementedException();
    public Index(IEqualityComparer<TKey> comparer) => throw new NotImplementedException();
}
