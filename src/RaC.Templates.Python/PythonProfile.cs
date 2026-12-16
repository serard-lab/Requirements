using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Python;

/// <summary>The names that every Python template derives from the model, so that they agree with each other.</summary>
public sealed class PythonWorkspace(ScaffoldModel model, PythonVersion version)
{
    public ScaffoldModel Model => model;
    public PythonVersion Version => version;

    /// <summary>The specification ID in kebab case, such as result. It names the distributions.</summary>
    public string Name { get; } = Naming.Kebab(model.Id);

    public string RequirementsDistribution => $"{Name}-requirements";
    public string RequirementsFolder => $"packages/{RequirementsDistribution}";
    /// <summary>The import name of the requirements package, such as result_requirements.</summary>
    public string RequirementsModule => RequirementsDistribution.Replace('-', '_');

    /// <summary>The Containerfile of the image that rac test builds, such as toolchains/python-3.15.Containerfile.</summary>
    public string Containerfile => $"toolchains/python-{Version.Python}.Containerfile";

    /// <summary>The test function and its module of a criterion, such as test_ac_map_001.</summary>
    public static string TestName(AcceptanceCriterion criterion) => "test_" + Naming.Kebab(criterion.LocalId).Replace('-', '_');
}

/// <summary>A Python profile: one Python version and one test framework.</summary>
public abstract class PythonProfile : Profile<PythonWorkspace>
{
    public abstract override PythonVersion Version { get; }

    protected override PythonWorkspace Workspace(ScaffoldModel model) => new(model, Version);
}

/// <summary>A template of Python files, with the language's escaping at hand.</summary>
public abstract class PythonTemplate : FileTemplate<PythonWorkspace>
{
    /// <summary>A string literal, with its quotes.</summary>
    protected static Code Literal(string text) => PythonLanguage.Instance.Literal(text);

    /// <exception cref="ArgumentException">The text cannot be written as a name.</exception>
    protected static Code Identifier(string text) => PythonLanguage.Instance.Identifier(text);
}
