namespace Library.PowerShell;

public sealed class Lookup<TKey, TValue, TMaker> where TKey : notnull where TValue : notnull where TMaker : AbstractStore<TValue>, new()
{
    public TMaker Make(TKey key) => throw new NotImplementedException();
}
