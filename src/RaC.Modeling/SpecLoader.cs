using System.Reflection;
using System.Runtime.Loader;
using System.Text.RegularExpressions;
using RaC.Sdk;

namespace RaC.Modeling;

/// <summary>
/// Loads a built specification. It runs the specification's code, so only load one that you trust. RaC does not build
/// it: that needs a .NET SDK, which the computer or a container provides.
/// </summary>
public static partial class SpecLoader
{
    /// <summary>The full path of a specification's project, given as the project or its folder. Null when it is given as an assembly.</summary>
    /// <exception cref="FileNotFoundException">Nothing is there, or the folder does not hold exactly one project.</exception>
    public static string? FindProject(string path)
    {
        path = Path.GetFullPath(path);
        if (Directory.Exists(path))
            path = Directory.GetFiles(path, "*.csproj") switch
            {
                [var project] => project,
                [] => throw new FileNotFoundException($"{path} holds no project. Give the specification's .csproj.", path),
                var several => throw new FileNotFoundException($"{path} holds several projects. Give one of them: {string.Join(", ", several.Select(Path.GetFileName).Order(StringComparer.Ordinal))}.", path)
            };
        if (!File.Exists(path)) throw new FileNotFoundException($"{path} does not exist.", path);
        return path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ? path : null;
    }

    /// <summary>The assembly of a specification, given as a project, as the folder of its project, or as the assembly itself.</summary>
    /// <param name="path">Such as examples/Builder/Builder.Rac/Builder.Rac.csproj, or examples/Builder/Builder.Rac.</param>
    /// <param name="configuration">The build configuration of a project's output.</param>
    /// <param name="framework">The target framework of a project's output. Null takes the latest one that this process can load.</param>
    /// <exception cref="InvalidDataException">The project is not built, or its sources are newer than its output.</exception>
    public static string FindAssembly(string path, string configuration = "Release", string? framework = null)
    {
        path = Path.GetFullPath(path);
        if (FindProject(path) is not { } found) return path;
        path = found;

        var folder = Path.GetDirectoryName(path)!;
        var output = Path.Combine(folder, "bin", configuration);
        var name = Path.GetFileNameWithoutExtension(path) + ".dll";
        var build = $"Run: dotnet build \"{path}\" -c {configuration}";
        framework ??= !Directory.Exists(output) ? null : Directory.EnumerateDirectories(output).Select(Path.GetFileName)
            .Where(known => known != null && File.Exists(Path.Combine(output, known, name)) && Major(known) is { } major && major <= Environment.Version.Major)
            .MaxBy(known => Major(known!));
        if (framework == null || !File.Exists(Path.Combine(output, framework, name)))
            throw new InvalidDataException($"{name} is not built for {configuration}{(framework == null ? "" : " " + framework)}. {build}");

        var assembly = Path.Combine(output, framework, name);
        var built = File.GetLastWriteTimeUtc(assembly);
        var newer = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories).Append(path)
            .Where(file => Path.GetRelativePath(folder, file).Split(Path.DirectorySeparatorChar)[0] is not ("bin" or "obj"))
            .FirstOrDefault(file => File.GetLastWriteTimeUtc(file) > built);
        return newer == null ? assembly : throw new InvalidDataException($"{Path.GetFileName(newer)} is newer than {name}. {build}");
    }

    /// <summary>The only specification of an assembly.</summary>
    /// <exception cref="InvalidDataException">The assembly has no specification, or several, or it cannot be loaded.</exception>
    public static Specification Load(string assembly)
    {
        try
        {
            var types = new Context(assembly).LoadFromAssemblyPath(assembly).GetExportedTypes()
                .Where(type => type.IsSubclassOf(typeof(Specification)) && !type.IsAbstract).ToArray();
            return types.Length == 1 ? (Specification)Activator.CreateInstance(types[0])!
                : throw new InvalidDataException($"{Path.GetFileName(assembly)} has {types.Length} specifications, and one is expected{(types.Length == 0 ? "" : ": " + string.Join(", ", types.Select(type => type.Name)))}.");
        }
        catch (Exception error) when (error is BadImageFormatException or FileLoadException or TypeLoadException or MissingMethodException)
        {
            throw new InvalidDataException($"{assembly} cannot be loaded: {error.Message}", error);
        }
    }

    private static int? Major(string framework) => Framework().Match(framework) is { Success: true } match ? int.Parse(match.Groups[1].Value) : null;

    [GeneratedRegex(@"\Anet([0-9]+)\.[0-9]+\z")]
    private static partial Regex Framework();

    // The specification's own output folder holds its product. RaC.Sdk must be the one that this process uses, or its
    // types would not match.
    private sealed class Context(string assembly) : AssemblyLoadContext(Path.GetFileNameWithoutExtension(assembly))
    {
        private readonly string folder = Path.GetDirectoryName(assembly)!;

        protected override Assembly? Load(AssemblyName name)
        {
            if (name.Name == typeof(Specification).Assembly.GetName().Name) return typeof(Specification).Assembly;
            var file = Path.Combine(folder, name.Name + ".dll");
            return File.Exists(file) ? LoadFromAssemblyPath(file) : null;
        }
    }
}
