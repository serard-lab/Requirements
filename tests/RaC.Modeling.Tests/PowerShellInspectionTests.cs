using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.CSharp;
using RaC.Interchange.Sysml;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;
using RaC.Scaffold;
using RaC.Scaffold.Model;
using RaC.Templates.PowerShell;

namespace RaC.Modeling.Tests;

/// <summary>
/// M5 for PowerShell: Payments and Contracts are generated as modules, whose classes PowerShell's parser reads and whose
/// C# types RaC's C# reader reads. What the parser read of the generated scripts is a fixture, which these tests change as
/// an edit of a script would; the C# is read from the files themselves. scripts/Test-DesignInspection.ps1 -Target
/// powershell runs the parser and checks that it still writes the fixture.
/// </summary>
[TestClass]
public sealed class PowerShellInspectionTests
{
    private const string Messages = "models/system/SagaMessages.sysml", Refinement = "models/design/Payments.design.uml";
    private const string Script = "Payments.PowerShell/modules/Payments/Payments.psm1", Request = "Contracts.PowerShell/modules/Contracts/Types/RequestPayment.cs";

    private static readonly Profile PowerShell = new ScaffolderBuilder().AddPack<PowerShellPack>().Build().Profile("powershell");

    private static Generation Generate(SagaCopy copy) => DesignGenerator.Preview(copy.Load(), "Payments", "powershell", PowerShell, product => product + ".PowerShell");

    private static (SagaCopy Copy, Dictionary<string, string> Files) Generated()
    {
        var copy = new SagaCopy();
        copy.Accept();
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(Generate(copy).Token!, Generate(copy)).Status);
        return (copy, copy.Snapshot());
    }

    private static PowerShellDeclarations Fixture(string product) =>
        PowerShellReader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Declarations", "powershell", $"{product}.declarations.json")));

    /// <summary>What the parser read, as the fixture has it, changed for some products as a test says, and the C# of the files.</summary>
    private static ProductCode Code(Dictionary<string, Func<PowerShellDeclarations, PowerShellDeclarations>>? changes = null) => new("powershell", product => product + ".PowerShell", PowerShellReader.Version, reading =>
    {
        var declarations = Fixture(reading.Product);
        if (changes?.GetValueOrDefault(reading.Product) is { } change) declarations = change(declarations);
        var folder = Path.Combine(reading.Workspace, PowerShellReader.Folder(reading.Product));
        var sources = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(file => file.EndsWith(".psm1") || file.EndsWith(".cs") && PowerShellReader.IsDesigned(file)).Order(StringComparer.Ordinal)
            .Select(file => (Path.GetRelativePath(reading.Workspace, file).Replace('\\', '/'), File.ReadAllText(file))).ToList();
        var csharp = CSharpSourceReader.Read(reading.Product, PowerShellTransformer.Namespace(reading.Product),
            [.. sources.Where(file => file.Item1.EndsWith(".cs")).Select(file => new CSharpSource($"{reading.Shown}/{file.Item1}", file.Item2))], reading.Others, PowerShellTransformer.Suffix);
        var read = PowerShellReader.Read(reading.Product, reading.Shown, declarations,
            (csharp.Model, csharp.Locations, [.. csharp.Unread.Select(unread => new PowerShellUnread(unread.Location, unread.Subject, unread.Reason))]), reading.Expected, reading.Others);
        return new(new(read.Model, read.Locations, [.. read.Unread.Select(unread => (unread.Location, unread.Subject, unread.Reason))]), sources, [.. csharp.Errors, .. read.Errors]);
    });

    private static Inspection Inspect(SagaCopy copy, ProductCode? code = null) => DesignInspector.Preview(copy.Load(), "Payments", code ?? Code());

    private static string Shown(Inspection inspection) =>
        string.Join("\n", inspection.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()).Concat(inspection.Findings.Select(finding => finding.ToString())).Append(inspection.Message));

    /// <summary>The declarations with one class changed.</summary>
    private static PowerShellDeclarations Change(PowerShellDeclarations declarations, string type, Func<PowerShellDeclaredType, PowerShellDeclaredType> change) => declarations with
    {
        Files = [.. declarations.Files.Select(file => file with { Types = file.Types?.Select(each => each.Name == type ? change(each) : each).ToList() })]
    };

    private static PowerShellDeclaredMember Method(string name, int line, string? returns, bool hidden, params PowerShellDeclaredParameter[] parameters) =>
        new(name, line, 5, "method", returns, hidden, false, null) { Parameters = parameters };

    // ---- What PowerShell gives back is what the designs gave ----

    [TestMethod]
    public void ThePowerShellOfTheDesignsReadsBackAsTheDesigns()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        var designs = Fixtures.SagaDesigns();
        var payments = UmlToProduct.Project(designs, "payments").Model!.Product!;
        var observed = new List<CodeRead>();
        var code = Code();
        var inspection = DesignInspector.Preview(copy.Load(), "Payments", code with
        {
            Read = reading =>
            {
                var read = code.Read(reading);
                observed.Add(read);
                return read;
            }
        });
        Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
        var read = observed.Single(each => each.Product.Model.Name == "Payments").Product;
        Assert.AreEqual(payments.Describe(), read.Model.Describe());
        Assert.IsEmpty(read.Unreadable);
        // The class is PowerShell, and the ports that it implements are C#.
        Assert.AreEqual($"{Script}(9,5)", read.Locations["PaymentAdapter.ProcessPayment"]);
        Assert.AreEqual("Payments.PowerShell/modules/Payments/Types/PaymentPortInput.cs(5,18)", read.Locations["PaymentPortInput"]);
    }

    [TestMethod]
    public void GeneratedPowerShellThatNobodyChangedAsksForNothing()
    {
        var (copy, files) = Generated();
        using var _ = copy;
        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
        Assert.IsEmpty(inspection.Findings);
        Assert.IsNull(inspection.Token);
        Assert.IsEmpty(inspection.Files, "The generation recorded what each type agreed with, the classes of the module's script included.");
        SagaCopy.AssertSame(files, copy.Snapshot());
    }

    // ---- What PowerShell loses, the design binds ----

    [TestMethod]
    public void PowerShellSaysLessThanTheDesignAndTheDesignSaysTheRest()
    {
        // A parameter named input takes Value, a class that can be absent is the class, and PowerShell ignores case.
        var expected = new ProductModel("Ledger",
        [
            new("Book", TypeShape.Class)
            {
                Constructors = [[]],
                Methods = [new("Add", [new("input", new BasicRef(BasicType.Text)), new("previous", new OptionalRef(new DeclaredRef("Ledger", "Book", []))), new("count", new OptionalRef(new BasicRef(BasicType.Int64)))], null)]
            }
        ]);
        var declarations = new PowerShellDeclarations(PowerShellReader.Version, [new("modules/Ledger/Ledger.psm1", null, [], [
            new("class", "Book", 1, 1, [], [Method("add", 2, "void", false, new("inputValue", 2, 15, "string", false), new("previous", 2, 37, "Book", false), new("count", 2, 55, "Nullable[long]", false))])
        ], [])]);
        var none = (new ProductModel("Ledger", []), (IReadOnlyDictionary<string, string>)new Dictionary<string, string>(), (IReadOnlyList<PowerShellUnread>)[]);
        var read = PowerShellReader.Read("Ledger", "Ledger.PowerShell", declarations, none, expected, new Dictionary<string, IReadOnlySet<string>>());
        Assert.AreEqual(expected.Describe(), read.Model.Describe());
        Assert.IsEmpty(read.Unread);

        // Without the design, the parameter keeps the name of the automatic variable, and the class is not optional.
        var bare = PowerShellReader.Read("Ledger", "Ledger.PowerShell", declarations, none, null, new Dictionary<string, IReadOnlySet<string>>()).Model.Types.Single().Methods.Single();
        Assert.AreEqual("input", bare.Parameters[0].Name);
        Assert.IsInstanceOfType<DeclaredRef>(bare.Parameters[1].Type);
        Assert.AreEqual("add", bare.Name);
    }

    [TestMethod]
    public void AScriptThatPowerShellCannotParseStopsTheInspection()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        var broken = Code(new() { ["Payments"] = declarations => declarations with { Files = [.. declarations.Files.Select(file => file.Path.EndsWith("Payments.psm1") ? file with { Error = "(9,52): Missing closing '}' in statement block or type definition.", Types = null } : file)] } });
        var inspection = Inspect(copy, broken);
        Assert.AreEqual(DesignStatus.Invalid, inspection.Status);
        StringAssert.Contains(Shown(inspection), $"{Script}: (9,52): Missing closing '}}'");
        Assert.IsNull(inspection.Token);

        Assert.ThrowsExactly<InvalidDataException>(() => PowerShellReader.Parse("""{"reader": "0.9.0", "files": []}"""));
    }

    // ---- §4 for PowerShell ----

    [TestMethod]
    public void AHiddenMemberIsNotPartOfTheDesign()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Script, text => text.ReplaceOnce("class PaymentAdapter : PaymentPortInput {\n", "class PaymentAdapter : PaymentPortInput {\n    hidden [int] $attempts = 0\n\n    hidden [void] Remember([int] $attempt) {\n        $this.attempts = $attempt\n    }\n\n"));
        var edited = copy.Snapshot();
        var code = Code(new()
        {
            ["Payments"] = declarations => Change(declarations, "PaymentAdapter", type => type with
            {
                Members = [new("attempts", 5, 5, "property", "int", true, false, "0"), Method("Remember", 7, "void", true, new PowerShellDeclaredParameter("attempt", 7, 28, "int", false)), .. type.Members]
            })
        });

        var inspection = Inspect(copy, code);
        Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
        var generation = Generate(copy);
        Assert.AreEqual(DesignStatus.Clean, generation.Status);
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(generation.Token!, Generate(copy)).Status);
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    [TestMethod]
    public void AFieldOfAContractInTheCSharpOfAModuleGoesBackToTheSystem()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("int Attempt", "string Attempt"));

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual("RequestPayment.Attempt", finding.Subject);
        Assert.AreEqual(Messages, finding.Owner);
        Assert.AreEqual($"{Request}(3,60)", finding.Location);
        CollectionAssert.Contains(finding.Impact.ToArray(), "uses it: Orders (csharp, rust, typescript)");
        StringAssert.Matches(inspection.Token, new(@"\Ainspect:payments@powershell:[0-9a-f]{32}\z"));

        Assert.AreEqual(DesignStatus.Clean, DesignInspector.Apply(copy.Manifest, inspection.Token!, Code()).Status);
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Root, Messages)), "attribute attempt : String");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status, Shown(Inspect(copy)));
    }

    [TestMethod]
    public void APublicMethodOfAPowerShellClassIsARefinementOfItsPlanOnly()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Script, text => text.ReplaceOnce("    [void] ProcessPayment(", "    [void] Refund([Contracts.PowerShell.RequestPayment] $request) {\n        throw [System.NotImplementedException]::new()\n    }\n\n    [void] ProcessPayment("));
        var code = Code(new()
        {
            ["Payments"] = declarations => Change(declarations, "PaymentAdapter", type => type with
            {
                Members = [.. type.Members, Method("Refund", 9, "void", false, new PowerShellDeclaredParameter("request", 9, 19, "Contracts.PowerShell.RequestPayment", false))]
            })
        });

        var inspection = Inspect(copy, code);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual("PaymentAdapter.Refund", finding.Subject);
        Assert.AreEqual($"{Script}(9,5)", finding.Location);
        Assert.AreEqual(Refinement, finding.Owner);
        Assert.AreEqual("operation-to-refinement@1.4.0", finding.Rule);

        Assert.AreEqual(DesignStatus.Clean, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Root, Refinement)), "name=\"refund\"");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy, code).Status, Shown(Inspect(copy, code)));
        Assert.AreEqual(DesignStatus.Conflict, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
    }

    [TestMethod]
    public void ARenamedFieldOfTheCSharpOfAModuleIsAmbiguous()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("string OrderId", "string OrderRef"));
        var edited = copy.Snapshot();

        var inspection = Inspect(copy);
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Ambiguous, finding.Kind, Shown(inspection));
        Assert.AreEqual("RequestPayment.OrderRef", finding.Subject);
        Assert.IsNull(inspection.Token);
        Assert.IsEmpty(inspection.Files);
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    // ---- The reverse rules write what they write from C# ----

    // ---- rac design patch with a patcher of files ----

    [TestMethod]
    public void APatcherOfFilesChangesACopyThatIsReadAgainBeforeAnythingIsWritten()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        const string attempt = "attribute attempt : Integer {\n            doc /* 1 for";
        copy.Edit(Messages, text => text.ReplaceOnce(attempt, attempt.Replace("attempt", "tryCount")));
        copy.Accept();
        var before = copy.Snapshot();

        // A stand-in for the rename of a language: it renames the field where it is declared, in the copy that it is given.
        var calls = new List<(string Root, IReadOnlyList<PatchedProduct> Products, IReadOnlyList<CodeChange> Changes)>();
        IReadOnlyList<string> Rename(string root, IReadOnlyList<PatchedProduct> products, IReadOnlyList<CodeChange> changes, string tools)
        {
            Assert.AreEqual(Path.Combine(copy.Root, ".rac", "patch-tools"), tools);
            calls.Add((root, products, changes));
            foreach (var change in changes)
                File.WriteAllText(Path.Combine(root, change.File), File.ReadAllText(Path.Combine(root, change.File)).Replace("int Attempt", "int TryCount"));
            return [];
        }
        var patching = DesignPatcher.Preview(copy.Load(), "Payments", Code(), Rename);
        Assert.AreEqual(DesignStatus.Pending, patching.Status, string.Join("\n", patching.Diagnostics.Select(each => each.ToString()).Append(patching.Message)));
        var (root, products, changes) = calls.Single();
        StringAssert.StartsWith(root, Path.Combine(copy.Root, ".rac", "patch"));
        Assert.IsFalse(Directory.Exists(root), "The copy is removed once it is read.");
        CollectionAssert.AreEquivalent(new[] { "Contracts Contracts.PowerShell ", "Payments Payments.PowerShell Contracts" },
            products.Select(product => $"{product.Name} {product.Directory} {string.Join(",", product.Imports)}").ToArray());
        Assert.AreEqual(new CodeChange("Contracts", Request, 3, 57, new CodeRename("RequestPayment", "Attempt", "TryCount")), changes.Single());
        Assert.AreEqual("RequestPayment.Attempt", patching.Patched.Single().Subject);
        Assert.IsEmpty(patching.Left);
        CollectionAssert.AreEqual(new[] { $"update {Request}", "update Contracts.PowerShell/.rac-design.json" }, patching.Files.Select(file => $"{file.Action} {file.Path}").ToArray());
        StringAssert.Contains(patching.Texts.Single().After, "int TryCount");
        StringAssert.Matches(patching.Token, new(@"\Apatch:payments@powershell:[0-9a-f]{32}\z"));
        Assert.AreEqual(("payments", "powershell"), DesignPatcher.Selection(patching.Token!));
        SagaCopy.AssertSame(before, copy.Snapshot());

        var applied = DesignPatcher.Apply(copy.Manifest, patching.Token!, Code(), Rename);
        Assert.AreEqual(DesignStatus.Clean, applied.Status, applied.Message);
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Root, Request)), "int TryCount");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status);

        // A patcher that refuses leaves the finding, and there is nothing to apply.
        copy.Edit(Messages, text => text.ReplaceOnce("attribute tryCount : Integer {", "attribute tries : Integer {"));
        copy.Accept();
        var refused = DesignPatcher.Preview(copy.Load(), "Payments", Code(), (_, _, _, _) => ["RequestPayment.TryCount: no tool renames it."]);
        Assert.IsNull(refused.Token);
        Assert.AreEqual("RequestPayment.TryCount", refused.Left.Single().Subject);
        Assert.AreEqual("patch-refused", refused.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning).Code);
    }

    [TestMethod]
    public void ANewRecordOfAPlanInTheCSharpOfAModuleBecomesATypeOfItsRefinement()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        const string note = "Payments.PowerShell/modules/Payments/Types/PaymentNote.cs";
        copy.Write(note, File.ReadAllText(Path.Combine(copy.Root, Request)).Replace("RequestPayment", "PaymentNote").Replace("namespace Contracts.PowerShell", "namespace Payments.PowerShell"));
        ReverseRules.NewValueBecomesATypeOfThePlan(copy, "Payments", Code(), $"{note}(3,22)");
    }

    [TestMethod]
    public void ANewFieldOfAMessageInTheCSharpOfAModuleBecomesAnAttributeOfItsItem()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("int Attempt", "int Attempt, string? Currency"));
        ReverseRules.NewFieldBecomesAnAttribute(copy, "Payments", Code(), $"{Request}(3,74)");
    }

    [TestMethod]
    public void AnOptionalValueOrAListInTheCSharpOfAModuleBecomesAMultiplicityOfTheAttribute()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("int Attempt", "int? Attempt"));
        ReverseRules.OptionalOrListBecomesAMultiplicity(copy, "Payments", Code(),
            () => copy.Edit(Request, text => text.ReplaceOnce("int? Attempt", "IReadOnlyList<int> Attempt")), Code());
    }

    [TestMethod]
    public void ARenameInTheCSharpOfAModuleThatSomeoneDecidesRenamesTheAttributeAndKeepsItsId()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("int Attempt", "int Tries"));
        ReverseRules.DecidedRenameRenamesTheAttribute(copy, "Payments", Code());
    }
}
