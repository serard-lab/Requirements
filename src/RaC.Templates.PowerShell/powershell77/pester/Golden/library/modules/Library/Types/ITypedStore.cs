namespace Library.PowerShell;

public interface IStore<T, TError> where T : notnull where TError : Exception
{
    (string, int) Key();
}
