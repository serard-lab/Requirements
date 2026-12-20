namespace Library.PowerShell;

public static class Shelves
{
    public static TStore Fill<T, TStore>(TStore store, IEnumerable<T> values) where T : notnull where TStore : IStore<T> => throw new NotImplementedException("Not implemented: LIBRARY:OP-FILL");
}
