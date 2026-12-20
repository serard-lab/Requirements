namespace Library.PowerShell;

public class Entries<T> : List<T> where T : class
{
    public T[] Snapshot() => throw new NotImplementedException();
    public List<T> Recent(int count) => throw new NotImplementedException();
}
