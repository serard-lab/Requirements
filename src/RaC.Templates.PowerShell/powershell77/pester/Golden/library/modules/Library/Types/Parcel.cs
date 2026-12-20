namespace Library.PowerShell;

public sealed record Parcel<T>(T Content) where T : notnull
{
    public T Open() => throw new NotImplementedException();
    public PendingParcel<U> Wrap<U>(Func<T, U> map) where U : notnull => throw new NotImplementedException();
}
