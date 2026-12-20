using RaC.Scaffold.Model;

namespace RaC.Scaffold;

/// <summary>
/// The names that every template of a pack derives from the model, so that they agree with each other. Each pack derives
/// its own, such as PhpWorkspace, with the names of its packages and folders.
/// </summary>
public abstract class PackWorkspace(ScaffoldModel model)
{
    public ScaffoldModel Model => model;

    /// <summary>The target in rac.toolchain.json, which is the pack's name, such as php.</summary>
    public abstract string Target { get; }

    /// <summary>
    /// The lines that rac test runs the workspace on, the lowest first. The source is written for the first one, which is
    /// also the default. rac test --all runs each.
    /// </summary>
    public abstract IReadOnlyList<Runtime> Runtimes { get; }

    /// <summary>The products that rac publish puts in the local registry, by their package names. None by default.</summary>
    public virtual IReadOnlyList<string> Published => [];

    /// <summary>The Containerfile of a runtime's image, such as toolchains/php-8.5.Containerfile.</summary>
    public string Containerfile(Runtime runtime) => $"toolchains/{Target}-{runtime.Version}.Containerfile";
}

/// <summary>A pack's workspace, with the settings of the version that writes it.</summary>
public abstract class PackWorkspace<TVersion>(ScaffoldModel model, TVersion version) : PackWorkspace(model) where TVersion : PackVersion
{
    public TVersion Version => version;
}
