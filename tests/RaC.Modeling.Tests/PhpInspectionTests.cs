using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;
using RaC.Scaffold;
using RaC.Scaffold.Model;
using RaC.Templates.PHP;

namespace RaC.Modeling.Tests;

/// <summary>
/// M5 for PHP: Payments and Contracts are generated in PHP from the designs, then read back with PHP's own tokenizer.
/// The tokenizer's output for the generated files is a fixture, which these tests change as an edit of the code would;
/// scripts/Test-DesignInspection.ps1 -Target php runs the real tokenizer on the same files and checks that it still writes
/// the fixture, then makes the same edits in PHP files.
/// </summary>
[TestClass]
public sealed class PhpInspectionTests
{
    private const string Messages = "models/system/SagaMessages.sysml", Refinement = "models/design/Payments.design.uml";
    private const string Attempt = "Contracts.uml#contracts.property.request-payment-attempt";
    private const string Adapter = "Payments.PHP/packages/payments/src/PaymentAdapter.php", Request = "Contracts.PHP/packages/contracts/src/RequestPayment.php";

    private static readonly Profile Php = new ScaffolderBuilder().AddPack<PhpPack>().Build().Profile("php");

    private static Generation Generate(SagaCopy copy) => DesignGenerator.Preview(copy.Load(), "Payments", "php", Php, product => product + ".PHP");

    private static (SagaCopy Copy, Dictionary<string, string> Files) Generated()
    {
        var copy = new SagaCopy();
        copy.Accept();
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(Generate(copy).Token!, Generate(copy)).Status);
        return (copy, copy.Snapshot());
    }

    private static PhpDeclarations Fixture(string product) =>
        PhpReader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Declarations", "php", $"{product}.declarations.json")));

    /// <summary>What PHP's tokenizer read, as the fixture has it, changed for some products as a test says.</summary>
    private static ProductCode Code(Dictionary<string, Func<PhpDeclarations, PhpDeclarations>>? changes = null) => new("php", product => product + ".PHP", PhpReader.Version, reading =>
    {
        var declarations = Fixture(reading.Product);
        if (changes?.GetValueOrDefault(reading.Product) is { } change) declarations = change(declarations);
        var folder = Path.Combine(reading.Workspace, PhpReader.Folder(reading.Product));
        var sources = Directory.EnumerateFiles(folder, "*.php", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => (Path.GetRelativePath(reading.Workspace, file).Replace('\\', '/'), File.ReadAllText(file))).ToList();
        var read = PhpReader.Read(reading.Product, reading.Shown, declarations, reading.Expected, reading.Others);
        return new(new(read.Model, read.Locations, [.. read.Unread.Select(unread => (unread.Location, unread.Subject, unread.Reason))])
        {
            Ambiguous = [.. read.Ambiguous.Select(each => (each.Location, each.Subject, each.Reason))]
        }, sources, read.Errors);
    });

    private static Inspection Inspect(SagaCopy copy, ProductCode? code = null) => DesignInspector.Preview(copy.Load(), "Payments", code ?? Code());

    private static string Shown(Inspection inspection) =>
        string.Join("\n", inspection.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()).Concat(inspection.Findings.Select(finding => finding.ToString())).Append(inspection.Message));

    /// <summary>The declarations with one type changed.</summary>
    private static PhpDeclarations Change(PhpDeclarations declarations, string type, Func<PhpDeclaredType, PhpDeclaredType> change) => declarations with
    {
        Files = [.. declarations.Files.Select(file => file with { Types = file.Types?.Select(each => each.Name == type ? change(each) : each).ToList() })]
    };

    private static PhpDeclaredMember Method(string name, int line, IReadOnlyList<PhpDeclaredParameter> parameters, string? returns, params string[] modifiers) =>
        new("method", name, line, 21, modifiers.Length == 0 ? ["public"] : modifiers, [], null) { Parameters = parameters, Returns = returns };

    // ---- What PHP gives back is what the designs gave ----

    [TestMethod]
    public void ThePhpOfTheDesignsReadsBackAsTheDesigns()
    {
        var designs = Fixtures.SagaDesigns();
        var contracts = UmlToProduct.Project(designs, "contracts").Model!.Product!;
        var payments = UmlToProduct.Project(designs, "payments").Model!.Product!;
        var others = new Dictionary<string, IReadOnlySet<string>> { ["Contracts"] = contracts.Types.Select(type => type.Name).ToHashSet() };

        var read = PhpReader.Read("Contracts", "Contracts.PHP", Fixture("Contracts"), contracts, new Dictionary<string, IReadOnlySet<string>>());
        Assert.AreEqual(contracts.Describe(), read.Model.Describe());
        // The catalogue of the requirements is in another namespace, and in another package: it is not read.
        Assert.IsEmpty(read.Unread);
        Assert.AreEqual("Contracts.PHP/packages/contracts/src/RequestPayment.php(9,68)", read.Locations["RequestPayment.Attempt"]);

        read = PhpReader.Read("Payments", "Payments.PHP", Fixture("Payments"), payments, others);
        Assert.AreEqual(payments.Describe(), read.Model.Describe());
        Assert.AreEqual("Payments.PHP/packages/payments/src/PaymentAdapter.php(21,21)", read.Locations["PaymentAdapter.ProcessPayment"]);
        Assert.IsEmpty(read.Ambiguous);
    }

    [TestMethod]
    public void GeneratedPhpThatNobodyChangedAsksForNothing()
    {
        var (copy, files) = Generated();
        using var _ = copy;
        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
        Assert.IsEmpty(inspection.Findings);
        Assert.IsNull(inspection.Token);
        SagaCopy.AssertSame(files, copy.Snapshot());
    }

    // ---- What PHP loses, the design binds ----

    [TestMethod]
    public void PhpSaysLessThanTheDesignAndTheDesignSaysTheRest()
    {
        // PHP has one integer, and an array says its items in PHPDoc only.
        var expected = new ProductModel("Ledger", [new("Entry", TypeShape.Record) { Fields = [new("Amount", new BasicRef(BasicType.Int64)), new("Tags", new ListRef(new BasicRef(BasicType.Text)))] }]);
        PhpDeclaredParameter Field(string name, string type, int column) => new(name, 9, column, type, ["public"], false, false, false);
        var declarations = new PhpDeclarations(PhpReader.Version, [new("packages/ledger/src/Entry.php", null,
        [
            new("class", "Entry", "Ledger", new Dictionary<string, string>(), ["final", "readonly"], 7, 22, null, null, [], [],
                [Method("__construct", 9, [Field("amount", "int", 40), Field("tags", "array", 60)], null) with { Doc = "/**\n * @param list<string> $tags\n */" }])
        ])]);
        Assert.AreEqual(expected.Describe(), PhpReader.Read("Ledger", "Ledger.PHP", declarations, expected, new Dictionary<string, IReadOnlySet<string>>()).Model.Describe());

        // Without the design, int is the integer of PHP, and an array without PHPDoc has no item type that RaC could guess.
        var bare = Change(declarations, "Entry", type => type with { Members = [type.Members[0] with { Doc = null }] });
        StringAssert.Contains(PhpReader.Read("Ledger", "Ledger.PHP", bare, null, new Dictionary<string, IReadOnlySet<string>>()).Model.Describe(),
            "field Amount: int32\n  field Tags: array");
    }

    [TestMethod]
    public void AFileThatPhpCannotParseStopsTheInspection()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        var broken = Code(new() { ["Payments"] = declarations => declarations with { Files = [.. declarations.Files.Select(file => file.Path.EndsWith("PaymentAdapter.php") ? file with { Error = "Line 21: syntax error, unexpected token \"}\"", Types = null } : file)] } });
        var inspection = Inspect(copy, broken);
        Assert.AreEqual(DesignStatus.Invalid, inspection.Status);
        StringAssert.Contains(Shown(inspection), "Payments.PHP/packages/payments/src/PaymentAdapter.php: Line 21: syntax error");
        Assert.IsNull(inspection.Token);

        Assert.ThrowsExactly<InvalidDataException>(() => PhpReader.Parse("""{"reader": "0.9.0", "files": []}"""));
    }

    // ---- §4 for PHP ----

    [TestMethod]
    public void APrivateChangeOfPhpIsNotPartOfTheDesign()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Adapter, text => text.ReplaceOnce("    // The state goes here.", "    /** @var array<string, int> */\n    private array $attempts = [];\n\n    private function remember(string $orderId, int $attempt): void\n    {\n        $this->attempts[$orderId] = $attempt;\n    }"));
        var edited = copy.Snapshot();
        var code = Code(new()
        {
            ["Payments"] = declarations => Change(declarations, "PaymentAdapter", type => type with
            {
                Members = [new("property", "attempts", 13, 19, ["private"], [], "/** @var array<string, int> */") { Type = "array" },
                    Method("remember", 15, [new("orderId", 15, 46, "string", [], false, false, false), new("attempt", 15, 67, "int", [], false, false, false)], "void", "private"), .. type.Members]
            })
        });

        var inspection = Inspect(copy, code);
        Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
        // The next generation leaves the file as its author wrote it.
        var generation = Generate(copy);
        Assert.AreEqual(DesignStatus.Clean, generation.Status);
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(generation.Token!, Generate(copy)).Status);
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    [TestMethod]
    public void AFieldOfAContractInPhpGoesBackToTheSystem()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("public int $attempt", "public string $attempt"));
        var code = Code(new()
        {
            ["Contracts"] = declarations => Change(declarations, "RequestPayment", type => type with
            {
                Members = [type.Members[0] with { Parameters = [type.Members[0].Parameters[0], type.Members[0].Parameters[1] with { Type = "string", Column = 71 }] }]
            })
        });

        var inspection = Inspect(copy, code);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual("RequestPayment.Attempt", finding.Subject);
        Assert.AreEqual(Attempt, finding.Element);
        Assert.AreEqual(Messages, finding.Owner);
        Assert.AreEqual("type-to-type@1.3.0", finding.Rule);
        Assert.AreEqual($"{Request}(9,71)", finding.Location);
        CollectionAssert.Contains(finding.Impact.ToArray(), "uses it: Orders (csharp, rust, typescript)");
        Assert.AreEqual($"{Messages}(11,29): 'Integer' becomes 'String'", inspection.Edits.Single().ToString());
        StringAssert.Matches(inspection.Token, new(@"\Ainspect:payments@php:[0-9a-f]{32}\z"));

        Assert.AreEqual(DesignStatus.Clean, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Root, Messages)), "attribute attempt : String");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy, code).Status, Shown(Inspect(copy, code)));
    }

    [TestMethod]
    public void APublicOperationOfPhpIsARefinementOfItsPlanOnly()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Adapter, text => text.ReplaceOnce("    public function processPayment(", "    public function refund(RequestPayment $request): void\n    {\n        throw new \\LogicException('Not yet implemented');\n    }\n\n    public function processPayment("));
        var code = Code(new()
        {
            ["Payments"] = declarations => Change(declarations, "PaymentAdapter", type => type with
            {
                Members = [.. type.Members, Method("refund", 21, [new("request", 21, 43, "\\Contracts\\RequestPayment", [], false, false, false)], "void")]
            })
        });

        var inspection = Inspect(copy, code);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual("PaymentAdapter.Refund", finding.Subject);
        Assert.AreEqual(Refinement, finding.Owner);
        Assert.AreEqual("operation-to-refinement@1.3.0", finding.Rule);
        Assert.IsEmpty(inspection.Edits);
        Assert.IsFalse(inspection.Files.Any(file => file.Path.EndsWith(".sysml")));

        Assert.AreEqual(DesignStatus.Clean, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Root, Refinement)), "name=\"refund\"");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy, code).Status, Shown(Inspect(copy, code)));
        // The token of the inspection before is stale now.
        Assert.AreEqual(DesignStatus.Conflict, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
    }

    [TestMethod]
    public void APropertyOrAnOperationWithoutParametersIsAmbiguous()
    {
        var (copy, files) = Generated();
        using var _1 = copy;
        copy.Edit(Adapter, text => text.ReplaceOnce("    public function processPayment(", "    public function pending(): int\n    {\n        return 0;\n    }\n\n    public function processPayment("));
        var edited = copy.Snapshot();
        var code = Code(new() { ["Payments"] = declarations => Change(declarations, "PaymentAdapter", type => type with { Members = [.. type.Members, Method("pending", 21, [], "int")] }) });

        var inspection = Inspect(copy, code);
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Ambiguous, finding.Kind, Shown(inspection));
        Assert.AreEqual("PaymentAdapter.Pending", finding.Subject);
        Assert.AreEqual($"{Adapter}(21,21)", finding.Location);
        StringAssert.Contains(finding.Message, "pending() takes nothing and returns int: the transformer writes a property Pending of the design and an operation pending() without parameters the same way.");
        // Nothing is proposed, and nothing is written.
        Assert.IsNull(inspection.Token);
        Assert.IsEmpty(inspection.Files);
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    // ---- The reverse rules write what they write from C# ----

    /// <summary>The declarations with the parameter attempt of RequestPayment's constructor changed.</summary>
    private static Func<PhpDeclarations, PhpDeclarations> RequestAttempt(Func<PhpDeclaredParameter, PhpDeclaredParameter> change, string? doc = null) =>
        declarations => Change(declarations, "RequestPayment", type => type with
        {
            Members = [type.Members[0] with { Doc = doc, Parameters = [.. type.Members[0].Parameters.Select(parameter => parameter.Name == "attempt" ? change(parameter) : parameter)] }]
        });

    [TestMethod]
    public void ANewFieldOfAMessageInPhpBecomesAnAttributeOfItsItem()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("public int $attempt", "public int $attempt, public ?string $currency"));
        var code = Code(new()
        {
            ["Contracts"] = declarations => Change(declarations, "RequestPayment", type => type with
            {
                Members = [type.Members[0] with { Parameters = [.. type.Members[0].Parameters, new("currency", 9, 93, "?string", ["public"], false, false, false)] }]
            })
        });
        ReverseRules.NewFieldBecomesAnAttribute(copy, "Payments", code, $"{Request}(9,93)");
    }

    [TestMethod]
    public void AnOptionalValueOrAListInPhpBecomesAMultiplicityOfTheAttribute()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("public int $attempt", "public ?int $attempt"));
        ReverseRules.OptionalOrListBecomesAMultiplicity(copy, "Payments", Code(new() { ["Contracts"] = RequestAttempt(parameter => parameter with { Type = "?int" }) }),
            () => copy.Edit(Request, text => text.ReplaceOnce("    public function __construct(", "    /**\n     * @param list<int> $attempt\n     */\n    public function __construct(").ReplaceOnce("public ?int $attempt", "public array $attempt")),
            Code(new() { ["Contracts"] = RequestAttempt(parameter => parameter with { Type = "array" }, "/**\n * @param list<int> $attempt\n */") }));
    }

    [TestMethod]
    public void ANewReadonlyClassOfAPlanInPhpBecomesATypeOfItsRefinement()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        const string note = "packages/payments/src/PaymentNote.php";
        copy.Write($"Payments.PHP/{note}", File.ReadAllText(Path.Combine(copy.Root, Request)).Replace("RequestPayment", "PaymentNote").Replace("namespace Contracts", "namespace Payments"));
        var code = Code(new()
        {
            ["Payments"] = declarations =>
            {
                var request = Fixture("Contracts").Files.Single(file => file.Path.EndsWith("/RequestPayment.php", StringComparison.Ordinal));
                return declarations with
                {
                    Files = [.. declarations.Files, request with { Path = note, Types = [.. request.Types!.Select(type => type with { Name = "PaymentNote", Namespace = "Payments" })] }]
                };
            }
        });
        ReverseRules.NewValueBecomesATypeOfThePlan(copy, "Payments", code, $"Payments.PHP/{note}(7,22)");
    }

    [TestMethod]
    public void ARenameOfPhpThatSomeoneDecidesRenamesTheAttributeAndKeepsItsId()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("public int $attempt", "public int $tries"));
        ReverseRules.DecidedRenameRenamesTheAttribute(copy, "Payments", Code(new() { ["Contracts"] = RequestAttempt(parameter => parameter with { Name = "tries" }) }));
    }
}
