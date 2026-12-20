namespace Builder.PowerShell;

/// <summary>
/// An object that may not exist yet. It is resolved once, by whoever wins. As a record of private fields, it equals no
/// other reference.
/// </summary>
public sealed record Reference<TClass> where TClass : notnull
{
    private readonly object _sync = new();
    private bool _isResolved;
    private TClass? _referenced;

    public Reference() { }
    public Reference(TClass reference) { _referenced = reference; _isResolved = true; }

    public static Reference<TClass> Unresolved() => new();
    public static Reference<TClass> Resolved(TClass reference) => new(reference);

    public bool IsResolved
    {
        get
        {
            lock (_sync)
            {
                return _isResolved;
            }
        }
    }

    // BUILDER:OP-RESOLVE
    public Reference<TClass> Resolve(TClass referenced)
    {
        if (referenced is null) throw new ArgumentNullException(nameof(referenced));

        lock (_sync)
        {
            if (_isResolved)
            {
                throw new InvalidOperationException("Reference already resolved.");
            }

            _referenced = referenced;
            _isResolved = true;
        }

        return this;
    }

    public bool TryResolved(out TClass referenced)
    {
        lock (_sync)
        {
            if (!_isResolved)
            {
                referenced = default!;
                return false;
            }

            referenced = _referenced!;
            return true;
        }
    }

    // BUILDER:OP-RESOLVED
    public TClass Resolved()
    {
        if (TryResolved(out var referenced))
        {
            return referenced;
        }

        throw new ReferenceNotResolvedException("Reference not resolved.");
    }
}
