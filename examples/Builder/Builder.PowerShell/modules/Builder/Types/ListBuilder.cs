namespace Builder.PowerShell;

/// <summary>
/// The items of a list whose items have a builder: values, and builders that it builds when the parent builds. The
/// values come first.
/// </summary>
public class ListBuilder<T, TBuilder>
    where T : notnull
    where TBuilder : AbstractBuilder<T>, new()
{
    private readonly List<T> _values = new();
    private readonly List<TBuilder> _builders = new();

    // BUILDER:OP-LIST-BUILDER-ADD
    public ListBuilder<T, TBuilder> Add(T value)
    {
        _values.Add(value);
        return this;
    }

    // BUILDER:OP-LIST-BUILDER-ADD-CONFIGURED
    public ListBuilder<T, TBuilder> Add(Action<TBuilder> configure)
    {
        var builder = new TBuilder();
        configure(builder);
        _builders.Add(builder);
        return this;
    }

    // BUILDER:OP-LIST-BUILDER-ADD-BUILDER
    public ListBuilder<T, TBuilder> Add(TBuilder builder)
    {
        _builders.Add(builder);
        return this;
    }

    // BUILDER:OP-LIST-BUILDER-BUILD
    public async Task<List<T>> BuildAsync(VisitedObjects visitedObjects, CancellationToken cancellationToken = default)
    {
        var list = new List<T>(_values);
        foreach (var b in _builders)
        {
            var result = await b.BuildAsync(visitedObjects, cancellationToken).ConfigureAwait(false);
            list.Add(result.ValueOrThrow().Resolved());
        }
        return list;
    }
}
