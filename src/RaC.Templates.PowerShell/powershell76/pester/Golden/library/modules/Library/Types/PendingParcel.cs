namespace Library.PowerShell;

public sealed class PendingParcel<T> where T : notnull
{
    public PendingParcel(Task<Parcel<T>> @value) => throw new NotImplementedException();
    public Task<T> OpenAsync() => throw new NotImplementedException("Not implemented: LIBRARY:OP-OPEN");
    public Parcel<T> Await(CancellationToken token = default) => throw new NotImplementedException();
}
