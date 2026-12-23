using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.CSharp;

/// <summary>The names that every C# template derives from the model, so that they agree with each other.</summary>
/// <param name="product">
/// The product that the workspace holds besides the tests, for a profile that writes it. Its name then names the workspace.
/// Null for a workspace of tests alone, whose product is the one that the specification was written against.
/// </param>
public sealed class CSharpWorkspace(ScaffoldModel model, CSharpVersion version, ProductModel? product = null) : PackWorkspace<CSharpVersion>(model, version)
{
    public override string Target => "csharp";

    /// <summary>The project of the product, which rac publish packs for the products that use it.</summary>
    public override IReadOnlyList<string> Published => product == null ? [] : [ProductProject];

    /// <summary>The framework of the version, with the SDK's image.</summary>
    public override IReadOnlyList<Runtime> Runtimes { get; } = [new(version.Framework, version.Image)];

    /// <summary>
    /// The specification ID in Pascal case, such as Result, or the name of the product when the workspace holds one. It
    /// names the solution and begins each project's name.
    /// </summary>
    public string Name { get; } = product?.Name ?? Naming.Pascal(model.Id);

    /// <summary>The product that the workspace holds, or null.</summary>
    public ProductModel? Product => product;

    /// <summary>The project of the product, which is also its package, such as Orders.CSharp.</summary>
    public string ProductProject => PackageOf(Name);

    /// <summary>The package of a product, by the name of the product.</summary>
    public static string PackageOf(string product) => product + CSharpTransformer.Suffix;

    public string Solution => $"{Name}.slnx";
    /// <summary>A project's name, which is also its folder, its assembly and its namespace.</summary>
    public string RequirementsProject => $"{Name}.Requirements";
    public string TestsProject => $"{Name}.Tests";

    public static string ProjectFile(string project) => $"{project}/{project}.csproj";
}

/// <summary>A C# profile: one C# version and one test framework.</summary>
public abstract class CSharpProfile : Profile<CSharpWorkspace>
{
    public abstract override CSharpVersion Version { get; }

    protected override CSharpWorkspace Workspace(ScaffoldModel model) => new(model, Version);
}

/// <summary>A template of C# files, with the language's escaping at hand.</summary>
public abstract class CSharpTemplate : FileTemplate<CSharpWorkspace>
{
    /// <summary>A string literal, with its quotes.</summary>
    protected static Code Literal(string text) => CSharpLanguage.Instance.Literal(text);

    /// <exception cref="ArgumentException">The text cannot be written as a name.</exception>
    protected static Code Identifier(string text) => CSharpLanguage.Instance.Identifier(text);

    /// <summary>A namespace, such as Result.Tests: each part is a name.</summary>
    protected static Code Namespace(string text) => Code.Join(Code.Of($"."), text.Split('.').Select(Identifier));
}
