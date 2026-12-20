namespace Library.PowerShell;

public abstract class AbstractStore<T> : IStore<T> where T : notnull
{
    public virtual Task<T> LoadAsync(CancellationToken token = default) => throw new NotImplementedException("Not implemented: LIBRARY:OP-LOAD");
    public string Key() => throw new NotImplementedException();
    protected virtual Task SaveAsync(T @value, CancellationToken token = default) => throw new NotImplementedException();
    protected abstract Exception Check(T @value);
    protected static string Describe(object? @value) => throw new NotImplementedException();
}
