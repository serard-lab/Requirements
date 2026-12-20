using RaC.Modeling;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Verification;
using RaC.Templates.CSharp;
using RaC.Templates.PHP;
using RaC.Templates.PowerShell;
using RaC.Templates.Python;
using RaC.Templates.Rust;
using RaC.Templates.TypeScript;
using Result.Rac;

namespace RaC.Scaffold.Tests;

internal static class Fixtures
{
    /// <summary>The packs that RaC ships, found the way a host finds them.</summary>
    public static Scaffolder BuiltIn { get; } = new ScaffolderBuilder()
        .AddPacks(typeof(CSharpPack).Assembly)
        .AddPacks(typeof(PhpPack).Assembly)
        .AddPacks(typeof(PowerShellPack).Assembly)
        .AddPacks(typeof(PythonPack).Assembly)
        .AddPacks(typeof(RustPack).Assembly)
        .AddPacks(typeof(TypeScriptPack).Assembly)
        .Build();

    /// <summary>Plans the Result fixture with a TypeScript pack, by default the built-in one.</summary>
    public static FilePlan PlanResult(string? version = null, TemplatePack? pack = null)
    {
        pack ??= new TypeScriptPack();
        return new ScaffolderBuilder().AddPack(pack).Build().Plan(pack.Name, StandardFixtures.Result, version);
    }

    public static string Content(this FilePlan plan, string path) => plan.Files.Single(file => file.Path == path).Content;
}

/// <summary>A directory in the test's output folder, deleted afterwards.</summary>
internal sealed class TestDirectory : IDisposable
{
    public string Root { get; } = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "test-directories", Guid.NewGuid().ToString("N"))).FullName;

    public TestDirectory Write(string path, string content)
    {
        var file = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
        return this;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
