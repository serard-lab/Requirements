using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PHP;

/// <summary>The names that every PHP template derives from the model, so that they agree with each other.</summary>
public sealed class PhpWorkspace(ScaffoldModel model, PhpVersion version)
{
    public ScaffoldModel Model => model;
    public PhpVersion Version => version;

    /// <summary>The specification ID in kebab case, such as result. It names the Composer packages.</summary>
    public string Name { get; } = Naming.Kebab(model.Id);

    /// <summary>The specification ID in Pascal case, such as Result. It begins every namespace.</summary>
    public string Namespace { get; } = Naming.Pascal(model.Id);

    public string RootPackage => $"rac-local/{Name}";
    public string RequirementsPackage => $"rac-local/{Name}-requirements";
    public string RequirementsFolder => $"packages/{Name}-requirements";
    public string RequirementsNamespace => $@"{Namespace}\Requirements";
    public string TestsNamespace => $@"{Namespace}\Tests";
    public string AcceptanceNamespace => $@"{TestsNamespace}\Acceptance";

    /// <summary>The test class of a criterion, such as AcMap001Test.</summary>
    public static string TestClass(AcceptanceCriterion criterion) => Naming.Pascal(criterion.LocalId) + "Test";

    /// <summary>The Containerfile of a runtime's image, such as toolchains/php-8.5.Containerfile.</summary>
    public static string Containerfile(PhpRuntime runtime) => $"toolchains/php-{runtime.Version}.Containerfile";
}

/// <summary>A PHP profile: one PHP version and one test framework.</summary>
public abstract class PhpProfile : Profile<PhpWorkspace>
{
    public abstract override PhpVersion Version { get; }

    protected override PhpWorkspace Workspace(ScaffoldModel model) => new(model, Version);
}

/// <summary>A template of PHP files, with the language's escaping at hand.</summary>
public abstract class PhpTemplate : FileTemplate<PhpWorkspace>
{
    /// <summary>A string literal, with its quotes.</summary>
    protected static Code Literal(string text) => PhpLanguage.Instance.Literal(text);

    /// <exception cref="ArgumentException">The text cannot be written as a name.</exception>
    protected static Code Identifier(string text) => PhpLanguage.Instance.Identifier(text);

    /// <summary>A namespace, such as Result\Tests: each part is a name.</summary>
    protected static Code Namespace(string text) => Code.Join(Code.Of($"\\"), text.Split('\\').Select(Identifier));
}
