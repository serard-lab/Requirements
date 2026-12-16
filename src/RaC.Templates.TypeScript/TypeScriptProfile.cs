using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.TypeScript;

/// <summary>The names that every TypeScript template derives from the model, so that they agree with each other.</summary>
public sealed class TypeScriptWorkspace(ScaffoldModel model, TypeScriptVersion version)
{
    public ScaffoldModel Model => model;
    public TypeScriptVersion Version => version;

    /// <summary>The specification ID in kebab case, such as result.</summary>
    public string Name { get; } = Naming.Kebab(model.Id);

    public string RequirementsPackage => $"@rac-local/{Name}-requirements";
    public string RequirementsFolder => $"packages/{Name}-requirements";
    public string TestsPackage => $"@rac-local/{Name}-tests";
    public string TestsFolder => $"packages/{Name}-tests";
    /// <summary>The Containerfile of the image that rac test builds, such as toolchains/typescript-26.Containerfile.</summary>
    public string Containerfile => $"toolchains/typescript-{Version.Node}.Containerfile";
}

/// <summary>A TypeScript profile: one TypeScript version and one test framework.</summary>
public abstract class TypeScriptProfile : Profile<TypeScriptWorkspace>
{
    public abstract override TypeScriptVersion Version { get; }

    protected override TypeScriptWorkspace Workspace(ScaffoldModel model) => new(model, Version);
}

/// <summary>A template of TypeScript files, with the language's escaping at hand.</summary>
public abstract class TypeScriptTemplate : FileTemplate<TypeScriptWorkspace>
{
    /// <summary>A string literal, with its quotes.</summary>
    protected static Code Literal(string text) => TypeScriptLanguage.Instance.Literal(text);

    /// <exception cref="ArgumentException">The text cannot be written as a name.</exception>
    protected static Code Identifier(string text) => TypeScriptLanguage.Instance.Identifier(text);
}
