namespace Library.PowerShell;

public abstract class AbstractStore<T, TError> : AbstractStore<T>, IStore<T, TError> where T : notnull where TError : Exception
{
    public override Task<T> LoadAsync(CancellationToken token = default) => throw new NotImplementedException();
    protected sealed override Exception Check(T @value) => throw new NotImplementedException();
    (string, int) IStore<T, TError>.Key() => throw new NotImplementedException();
}
