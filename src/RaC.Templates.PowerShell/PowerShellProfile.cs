using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PowerShell;

/// <summary>The names that every PowerShell template derives from the model, so that they agree with each other.</summary>
public sealed class PowerShellWorkspace(ScaffoldModel model, PowerShellVersion version) : PackWorkspace<PowerShellVersion>(model, version)
{
    public override string Target => "powershell";
    public override IReadOnlyList<Runtime> Runtimes => Version.Runtimes;

    /// <summary>The specification ID in Pascal case, such as Result. It names the catalogue.</summary>
    public string Name { get; } = Naming.Pascal(model.Id);

    /// <summary>The catalogue, such as requirements/Result.Requirements.g.psd1.</summary>
    public string Catalogue => $"requirements/{Name}.Requirements.g.psd1";

    /// <summary>
    /// The test file of a criterion, such as tests/AC-MAP-001.Tests.ps1. Pester runs the files whose names end with
    /// .Tests.ps1, and the ID as it is keeps two criteria apart.
    /// </summary>
    public static string TestFile(AcceptanceCriterion criterion) => $"tests/{Naming.FileName(criterion.LocalId)}.Tests.ps1";
}

/// <summary>A PowerShell profile: one PowerShell version and one test framework.</summary>
public abstract class PowerShellProfile : Profile<PowerShellWorkspace>
{
    public abstract override PowerShellVersion Version { get; }

    protected override PowerShellWorkspace Workspace(ScaffoldModel model) => new(model, Version);
}

/// <summary>A template of PowerShell files, with the language's escaping at hand.</summary>
public abstract class PowerShellTemplate : FileTemplate<PowerShellWorkspace>
{
    /// <summary>A string literal, with its quotes.</summary>
    protected static Code Literal(string text) => PowerShellLanguage.Instance.Literal(text);

    /// <exception cref="ArgumentException">The text cannot be written as a name.</exception>
    protected static Code Identifier(string text) => PowerShellLanguage.Instance.Identifier(text);
}
