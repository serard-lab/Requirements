using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.CSharp;

/// <summary>The names that every C# template derives from the model, so that they agree with each other.</summary>
public sealed class CSharpWorkspace(ScaffoldModel model, CSharpVersion version)
{
    public ScaffoldModel Model => model;
    public CSharpVersion Version => version;

    /// <summary>The specification ID in Pascal case, such as Result. It names the solution and begins each project's name.</summary>
    public string Name { get; } = Naming.Pascal(model.Id);

    public string Solution => $"{Name}.slnx";
    /// <summary>A project's name, which is also its folder, its assembly and its namespace.</summary>
    public string RequirementsProject => $"{Name}.Requirements";
    public string TestsProject => $"{Name}.Tests";
    /// <summary>The Containerfile of the image that rac test builds, such as toolchains/csharp-net11.0.Containerfile.</summary>
    public string Containerfile => $"toolchains/csharp-{Version.Framework}.Containerfile";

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
