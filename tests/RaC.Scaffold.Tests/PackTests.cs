using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Modeling;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Verification;
using RaC.Templates.TypeScript;
using RaC.Templates.TypeScript.Ts7.Vitest;

namespace RaC.Scaffold.Tests;

/// <summary>
/// Every profile's output equals the golden files its assembly embeds in &lt;version&gt;/&lt;profile&gt;/Golden/&lt;fixture&gt;/,
/// byte for byte. The golden files are edited by hand: no command rewrites them. scripts/Test-GoldenWorkspace.ps1
/// builds and runs them in their container.
/// </summary>
[TestClass]
public sealed class PackTests
{
    public static IEnumerable<object[]> Packs => Fixtures.BuiltIn.Packs.Select(pack => new object[] { pack.Name });

    [TestMethod]
    [DynamicData(nameof(Packs))]
    public void OutputMatchesTheGoldenFiles(string pack)
    {
        var problems = PackVerifier.Verify(Fixtures.BuiltIn.Pack(pack));
        Assert.IsEmpty(problems, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    [DataRow("csharp", "Result.Requirements/Acceptance.g.cs")]
    [DataRow("php", "packages/result-requirements/src/Ids.php", "rac.test-index.g.json")]
    [DataRow("powershell", "modules/Result/Result.Types.psm1", "modules/Result/Types/GlobalUsings.g.cs", "requirements/Result.Requirements.g.psd1")]
    [DataRow("python", "packages/result-requirements/src/result_requirements/ids_g.py")]
    [DataRow("rust", "crates/result_acceptance/tests/acceptance/main.rs", "crates/result_requirements/src/ids.rs", "rac.test-index.g.json")]
    [DataRow("typescript", "packages/result-requirements/src/ids.g.ts")]
    public void EachCriterionHasItsTest(string pack, params string[] generated)
    {
        var plan = Fixtures.BuiltIn.Plan(pack, StandardFixtures.Result);
        CollectionAssert.AreEqual(Enumerable.Range(1, 6).Select(n => $"RESULT:AC-MAP-00{n}").ToArray(),
            plan.Files.Select(file => file.SourceId).OfType<string>().ToArray());
        CollectionAssert.AreEqual(generated,
            plan.Files.Where(file => file.Ownership == FileOwnership.Generated).Select(file => file.Path).ToArray());
    }

    /// <summary>A workspace is named like its pack's project: Builder.PHP comes from RaC.Templates.PHP.</summary>
    [TestMethod]
    [DynamicData(nameof(Packs))]
    public void AWorkspaceFolderEndsLikeItsPack(string pack) =>
        Assert.AreEqual(Fixtures.BuiltIn.Pack(pack).GetType().Assembly.GetName().Name, "RaC.Templates." + Fixtures.BuiltIn.Pack(pack).Folder);

    [TestMethod]
    public void AChangedByteIsFound()
    {
        var problems = Verify(files => files.Select(file =>
            file.Path == "tsconfig.json" ? file with { Content = file.Content.Replace("\n", "\r\n") } : file));
        Assert.Contains("typescript ts7/vitest/result: tsconfig.json differs at line 1, byte 1: expected '{', generated '{\\r'.", problems);
        Assert.IsTrue(problems.Any(problem => problem.StartsWith("typescript: the output of version ts7 changed. Raise its generator version (1.3.0)", StringComparison.Ordinal)),
            string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void AnExtraOrAMissingFileIsFound()
    {
        var problems = Verify(files => files.Where(file => file.Path != "vitest.config.ts").Append(new("README.md", "x\n")));
        Assert.Contains("typescript ts7/vitest/result: README.md is generated, but has no golden file.", problems);
        Assert.Contains("typescript ts7/vitest/result: vitest.config.ts has a golden file, but is not generated.", problems);
    }

    [TestMethod]
    public void AProfileWithoutGoldenFilesIsFound()
    {
        var problems = PackVerifier.Verify(new TypeScriptPack([new OverrideTests.Ts8VitestProfile()]));
        Assert.AreEqual("typescript ts8/vitest: no golden case. Add ts8/vitest/Golden/<fixture>/ to RaC.Scaffold.Tests.", problems.Single());
    }

    private static IReadOnlyList<string> Verify(Func<IEnumerable<PlannedFile>, IEnumerable<PlannedFile>> change) =>
        PackVerifier.Verify(new TestPack("typescript", new Changed(new Ts7VitestProfile(), change)));

    /// <summary>A profile that changes the files of another one, and is checked against that one's golden files.</summary>
    private sealed class Changed(Profile inner, Func<IEnumerable<PlannedFile>, IEnumerable<PlannedFile>> change) : Profile
    {
        public override PackVersion Version => inner.Version;
        public override string Name => inner.Name;
        public override FilePlan Plan(ScaffoldModel model) => new(change(inner.Plan(model).Files));
        protected override Assembly GoldenAssembly => typeof(TypeScriptPack).Assembly;
    }
}

/// <summary>The checks that a pack passes before it is used.</summary>
[TestClass]
public sealed class RegistryTests
{
    private const string Digest = "sha256:0000000000000000000000000000000000000000000000000000000000000000";

    [TestMethod]
    [DataRow("Bad", "p", "1.0.0", Digest, "'Bad' is not a valid version name")]
    [DataRow("a", "P", "1.0.0", Digest, "'P' is not a valid profile name")]
    [DataRow("a", "p", "1.0", Digest, "the generator version of a, '1.0', is not like 1.0.0")]
    [DataRow("a", "p", "1.0.0", "sha1:0", "the output of a is not a sha256 digest")]
    public void InvalidProfilesAreRefused(string version, string profile, string generator, string output, string message)
    {
        var pack = new TestPack("sample", new Empty(new(version, generator, output), profile));
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => new ScaffolderBuilder().AddPack(pack).Build()).Message, message);
    }

    [TestMethod]
    public void AVersionHasOneSetting()
    {
        var pack = new TestPack("sample", new Empty(new("a", "1.0.0", Digest), "p"), new Empty(new("a", "2.0.0", Digest), "q"));
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => new ScaffolderBuilder().AddPack(pack).Build()).Message,
            "the profiles of version a give it different settings, generators or outputs");
    }

    [TestMethod]
    public void AProfileIsUnique()
    {
        var pack = new TestPack("sample", new Empty(new("a", "1.0.0", Digest), "p"), new Empty(new("a", "1.0.0", Digest), "p"));
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => new ScaffolderBuilder().AddPack(pack).Build()).Message,
            "version a has two profiles with the same name");
    }

    [TestMethod]
    public void TwoPacksCannotShareAName() =>
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() =>
            new ScaffolderBuilder().AddPacks(typeof(TypeScriptPack).Assembly).AddPack<TypeScriptPack>().Build()).Message, "Two packs are named typescript");

    [TestMethod]
    public void UnknownNamesListTheKnownOnes()
    {
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Fixtures.BuiltIn.Pack("go")).Message, "Available: csharp, php, powershell, python, rust, typescript.");
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Fixtures.BuiltIn.Profile("typescript", "ts6")).Message, "Available: ts7.");
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Fixtures.BuiltIn.Profile("typescript", null, "jest")).Message, "Available: vitest.");
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Fixtures.BuiltIn.Profile("csharp", "csharp13")).Message, "Available: csharp14, csharp15.");
        Assert.AreEqual("csharp15/mstest", Fixtures.BuiltIn.Profile("csharp").ToString(), "The latest C# version is the default.");
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Fixtures.BuiltIn.Profile("powershell", "powershell74")).Message, "Available: powershell76, powershell77.");
        Assert.AreEqual("powershell77/pester", Fixtures.BuiltIn.Profile("powershell").ToString(), "The latest PowerShell version is the default.");
    }

    private sealed class Empty(PackVersion version, string name) : Profile
    {
        public override PackVersion Version => version;
        public override string Name => name;
        public override FilePlan Plan(ScaffoldModel model) => new([]);
    }
}

internal sealed class TestPack(string name, params Profile[] profiles) : TemplatePack
{
    public override string Name => name;
    public override IReadOnlyList<Profile> Profiles => profiles;
}
