namespace Builder.PowerShell;

/// <summary>A list of builders, which makes and configures them, and lists their references.</summary>
public class BuilderList<TClass, TBuilder> : List<TBuilder>
    where TClass : class
    where TBuilder : IBuilder<TClass>, new()
{
    // BUILDER:OP-BUILDER-LIST-AS-REFERENCE-LIST
    public ReferenceList<TClass> AsReferenceList()
    {
        var references = this.Select(x => x.Reference());
        return new(references);
    }

    // BUILDER:OP-BUILDER-LIST-NEW
    public BuilderList<TClass, TBuilder> New(Action<TBuilder> body)
    {
        var builder = new TBuilder(); body(builder); Add(builder); return this;
    }
}
