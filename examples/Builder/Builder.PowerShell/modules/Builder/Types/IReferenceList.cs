namespace Builder.PowerShell;

/// <summary>A list of references, which reads and queries the objects of those that are resolved.</summary>
public interface IReferenceList<TClass> : IList<TClass> where TClass : class
{
    IEnumerable<TClass> AsEnumerable();

    IQueryable<TClass> Queryable { get; }

    TClass ElementAt(int index);

    bool Any(Func<TClass, bool> value);

    bool Any();

    void Add(Reference<TClass> reference);

    bool Contains(Reference<TClass> reference);
}
