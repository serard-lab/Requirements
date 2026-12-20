namespace Builder.PowerShell;

/// <summary>
/// Marks a PowerShell class whose builder Update-Builder, of the module BuilderGen, writes. Its options are named
/// arguments: [Builder(Instantiation = 'ctor', Exception = [InvalidOperationException])].
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class BuilderAttribute : Attribute
{
    /// <summary>When set, the builder derives from AbstractBuilder[T, TException], which builds in typed mode.</summary>
    public Type? Exception { get; set; }

    /// <summary>
    /// How the builder's CreateInstance makes the object: "init", the default, makes it with its constructor without
    /// arguments and sets the properties; "ctor" gives them to the constructor, in their order; "factory:Method" to a
    /// static method; "custom" leaves CreateInstance to a subclass.
    /// </summary>
    public string Instantiation { get; set; } = "init";
}
