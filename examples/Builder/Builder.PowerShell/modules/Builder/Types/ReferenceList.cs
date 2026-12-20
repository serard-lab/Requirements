using System.Collections;

namespace Builder.PowerShell;

/// <summary>
/// A list of references. It counts every reference, but reads, finds and enumerates only the objects of those that
/// are resolved. It finds an object by identity.
/// </summary>
public class ReferenceList<TClass> : IReferenceList<TClass> where TClass : class
{
    private readonly List<Reference<TClass>> _references;

    public ReferenceList(IEnumerable<Reference<TClass>> references)
    {
        _references = references?.ToList() ?? throw new ArgumentNullException(nameof(references));
    }

    public ReferenceList() { _references = []; }

    // BUILDER:OP-REFERENCE-LIST-AS-ENUMERABLE
    public IEnumerable<TClass> AsEnumerable()
    {
        foreach (var r in _references) if (r.IsResolved) yield return r.Resolved();
    }

    // BUILDER:OP-REFERENCE-LIST-ADD-REFERENCE
    public void Add(Reference<TClass> reference) => _references.Add(reference);

    // BUILDER:OP-REFERENCE-LIST-ADD
    public void Add(TClass instance) => _references.Add(new Reference<TClass>().Resolve(instance));

    // BUILDER:OP-REFERENCE-LIST-CONTAINS-REFERENCE
    public bool Contains(Reference<TClass> reference) => _references.Contains(reference);

    // BUILDER:OP-REFERENCE-LIST-CONTAINS
    public bool Contains(TClass instance)
    {
        foreach (var r in _references) if (r.IsResolved && r.Resolved() == instance) return true;
        return false;
    }

    public IQueryable<TClass> Queryable => AsEnumerable().AsQueryable();

    // BUILDER:OP-REFERENCE-LIST-ELEMENT-AT
    public TClass ElementAt(int index) => _references[index].Resolved();

    // BUILDER:OP-REFERENCE-LIST-ANY-MATCHING
    public bool Any(Func<TClass, bool> value)
    {
        foreach (var r in _references) if (r.IsResolved && value(r.Resolved())) return true;
        return false;
    }

    // BUILDER:OP-REFERENCE-LIST-ANY
    public bool Any()
    {
        foreach (var r in _references) if (r.IsResolved) return true;
        return false;
    }

    // BUILDER:OP-REFERENCE-LIST-ALL
    public bool All(Func<TClass, bool> value)
    {
        foreach (var r in _references) if (!(r.IsResolved && value(r.Resolved()))) return false;
        return true;
    }

    // BUILDER:OP-REFERENCE-LIST-WHERE
    public IEnumerable<TClass> Where(Func<TClass, bool> predicate)
    {
        foreach (var r in _references) if (r.IsResolved && predicate(r.Resolved())) yield return r.Resolved();
    }

    // BUILDER:OP-REFERENCE-LIST-SELECT
    public IEnumerable<TOtherClass> Select<TOtherClass>(Func<TClass, TOtherClass> mapper)
    {
        foreach (var r in _references) if (r.IsResolved) yield return mapper(r.Resolved());
    }

    // BUILDER:OP-REFERENCE-LIST-INDEX-OF
    public int IndexOf(TClass item)
    {
        for (int i = 0; i < _references.Count; i++) { var r = _references[i]; if (r.IsResolved && r.Resolved() == item) return i; }
        throw new InvalidOperationException("Item not found");
    }

    // BUILDER:OP-REFERENCE-LIST-INSERT
    public void Insert(int index, TClass item) => _references.Insert(index, new Reference<TClass>().Resolve(item));

    // BUILDER:OP-REFERENCE-LIST-REMOVE-AT
    public void RemoveAt(int index) => _references.RemoveAt(index);

    // BUILDER:OP-REFERENCE-LIST-CLEAR
    public void Clear() => _references.Clear();

    // BUILDER:OP-REFERENCE-LIST-COPY-TO
    public void CopyTo(TClass[] array, int arrayIndex)
    {
        var i = arrayIndex;
        foreach (var r in _references) if (r.IsResolved) array[i++] = r.Resolved();
    }

    // BUILDER:OP-REFERENCE-LIST-REMOVE
    public bool Remove(TClass item)
    {
        for (int i = 0; i < _references.Count; i++) { var r = _references[i]; if (r.IsResolved && r.Resolved() == item) { _references.RemoveAt(i); return true; } }
        return false;
    }

    // BUILDER:OP-REFERENCE-LIST-GET-ENUMERATOR
    public IEnumerator<TClass> GetEnumerator() => AsEnumerable().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public int Count => _references.Count;

    public bool IsReadOnly => false;

    public TClass this[int index]
    {
        get => _references[index].Resolved();
        set => _references[index] = new Reference<TClass>().Resolve(value);
    }
}
