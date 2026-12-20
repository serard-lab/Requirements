namespace Library.PowerShell;

public interface IStore<T> where T : notnull
{
    Task<T> LoadAsync(CancellationToken token = default);
    string Key();
}
