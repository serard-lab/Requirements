using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;
using RaC.Scaffold;
using RaC.Scaffold.Model;
using RaC.Templates.Python;

namespace RaC.Modeling.Tests;

/// <summary>
/// M5 for Python: Payments and Contracts are generated in Python from the designs, then read back with Python's ast
/// module. What ast read of the generated packages is a fixture, which these tests change as an edit of the code would;
/// scripts/Test-DesignInspection.ps1 -Target python runs declarations.py, checks that it still writes the fixture, then
/// makes the same edits in Python files.
/// </summary>
[TestClass]
public sealed class PythonInspectionTests
{
    private const string Messages = "models/system/SagaMessages.sysml", Refinement = "models/design/Payments.design.uml";
    private const string Attempt = "Contracts.uml#contracts.property.request-payment-attempt";
    private const string Adapter = "Payments.Python/packages/payments/src/payments/payment_adapter.py", Request = "Contracts.Python/packages/contracts/src/contracts/request_payment.py";

    private static readonly Profile Python = new ScaffolderBuilder().AddPack<PythonPack>().Build().Profile("python");

    private static Generation Generate(SagaCopy copy) => DesignGenerator.Preview(copy.Load(), "Payments", "python", Python, product => product + ".Python");

    private static (SagaCopy Copy, Dictionary<string, string> Files) Generated()
    {
        var copy = new SagaCopy();
        copy.Accept();
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(Generate(copy).Token!, Generate(copy)).Status);
        return (copy, copy.Snapshot());
    }

    private static PythonDeclarations Fixture(string product) =>
        PythonReader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Declarations", "python", $"{product}.declarations.json")));

    /// <summary>What ast read, as the fixture has it, changed for some products as a test says.</summary>
    private static ProductCode Code(Dictionary<string, Func<PythonDeclarations, PythonDeclarations>>? changes = null) => new("python", product => product + ".Python", PythonReader.Version, reading =>
    {
        var declarations = Fixture(reading.Product);
        if (changes?.GetValueOrDefault(reading.Product) is { } change) declarations = change(declarations);
        var folder = Path.Combine(reading.Workspace, PythonReader.Folder(reading.Product));
        var sources = Directory.EnumerateFiles(folder, "*.py", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => (Path.GetRelativePath(reading.Workspace, file).Replace('\\', '/'), File.ReadAllText(file))).ToList();
        var read = PythonReader.Read(reading.Product, reading.Shown, declarations, reading.Expected, reading.Others);
        return new(new(read.Model, read.Locations, [.. read.Unread.Select(unread => (unread.Location, unread.Subject, unread.Reason))]), sources, read.Errors);
    });

    private static Inspection Inspect(SagaCopy copy, ProductCode? code = null) => DesignInspector.Preview(copy.Load(), "Payments", code ?? Code());

    private static string Shown(Inspection inspection) =>
        string.Join("\n", inspection.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()).Concat(inspection.Findings.Select(finding => finding.ToString())).Append(inspection.Message));

    /// <summary>The declarations with one class changed.</summary>
    private static PythonDeclarations Change(PythonDeclarations declarations, string type, Func<PythonItem, PythonItem> change) => declarations with
    {
        Files = [.. declarations.Files.Select(file => file with { Items = file.Items?.Select(item => item is { Kind: "class" } && item.Name == type ? change(item) : item).ToList() })]
    };

    private static PythonItem Function(string name, int line, string? returns, params PythonParameter[] parameters) =>
        new() { Name = name, Line = line, Column = 5, Returns = returns, Parameters = [new("self", line, 5 + name.Length + 5, null, "regular", null), .. parameters] };

    private static PythonItem Field(string name, int line, string type) => new() { Kind = "field", Name = name, Line = line, Column = 5, Type = type };

    // ---- What ast gives back is what the designs gave ----

    [TestMethod]
    public void ThePythonOfTheDesignsReadsBackAsTheDesigns()
    {
        var designs = Fixtures.SagaDesigns();
        var contracts = UmlToProduct.Project(designs, "contracts").Model!.Product!;
        var payments = UmlToProduct.Project(designs, "payments").Model!.Product!;
        var others = new Dictionary<string, IReadOnlySet<string>> { ["Contracts"] = contracts.Types.Select(type => type.Name).ToHashSet() };

        var read = PythonReader.Read("Contracts", "Contracts.Python", Fixture("Contracts"), contracts, new Dictionary<string, IReadOnlySet<string>>());
        Assert.AreEqual(contracts.Describe(), read.Model.Describe());
        Assert.IsEmpty(read.Unread);
        Assert.IsEmpty(read.Errors);
        Assert.AreEqual($"{Request}(7,5)", read.Locations["RequestPayment.Attempt"]);

        read = PythonReader.Read("Payments", "Payments.Python", Fixture("Payments"), payments, others);
        Assert.AreEqual(payments.Describe(), read.Model.Describe());
        Assert.IsEmpty(read.Unread);
        Assert.AreEqual($"{Adapter}(7,1)", read.Locations["PaymentAdapter"]);
        Assert.AreEqual($"{Adapter}(13,5)", read.Locations["PaymentAdapter.ProcessPayment"]);
    }

    [TestMethod]
    public void GeneratedPythonThatNobodyChangedAsksForNothing()
    {
        var (copy, files) = Generated();
        using var _ = copy;
        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
        Assert.IsEmpty(inspection.Findings);
        Assert.IsNull(inspection.Token);
        SagaCopy.AssertSame(files, copy.Snapshot());
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Root, "Contracts.Python", DesignAgreement.FileName)), "request-payment");
    }

    // ---- What Python loses, the design binds ----

    [TestMethod]
    public void PythonSaysLessThanTheDesignAndTheDesignSaysTheRest()
    {
        // An int is the integer of the design, a list any list, and T | None = None a parameter with a default.
        var expected = new ProductModel("Ledger",
        [
            new("Book", TypeShape.Class)
            {
                Constructors = [[]],
                Properties = [new("Title", new BasicRef(BasicType.Text), PropertyAccess.Write)],
                Methods = [new("Add", [new("tags", new MutableListRef(new BasicRef(BasicType.Text))), new("note", new BasicRef(BasicType.Text)) { HasDefault = true }], new BasicRef(BasicType.Int64))]
            },
            new("Color", TypeShape.Enum) { Cases = ["DarkRed", "Blue"] }
        ]);
        PythonItem[] init =
        [
            new() { Kind = "import", Name = ".book", Line = 1, Column = 1, Names = ["Book"] },
            new() { Kind = "import", Name = ".color", Line = 2, Column = 1, Names = ["Color"] },
            new() { Kind = "assign", Name = "__all__", Line = 4, Column = 1, Value = "['Book', 'Color']" }
        ];
        PythonItem[] book =
        [
            new() { Kind = "import", Name = "typing", Line = 1, Column = 1, Names = ["Self"] },
            new()
            {
                Kind = "class", Name = "Book", Line = 4, Column = 1, Members =
                [
                    Function("title", 6, "str") with { Decorators = ["property"] },
                    Function("title", 10, "None", new PythonParameter("title", 10, 30, "str", "regular", null)) with { Decorators = ["title.setter"] },
                    Function("add", 13, "int", new("tags", 13, 23, "list[str]", "regular", null), new("note", 13, 40, "str | None", "regular", "None")),
                    Function("_remember", 16, "None")
                ]
            }
        ];
        PythonItem[] color =
        [
            new() { Kind = "import", Name = "enum", Line = 1, Column = 1, Names = ["Enum", "auto"] },
            new()
            {
                Kind = "class", Name = "Color", Line = 4, Column = 1, Bases = ["Enum"], Members =
                [
                    new() { Kind = "assign", Name = "DARK_RED", Line = 5, Column = 5, Value = "auto()" },
                    new() { Kind = "assign", Name = "BLUE", Line = 6, Column = 5, Value = "auto()" }
                ]
            }
        ];
        const string root = "packages/ledger/src/ledger/";
        var declarations = new PythonDeclarations(PythonReader.Version,
            [new(root + "__init__.py", null, null, init), new(root + "book.py", null, null, book), new(root + "color.py", null, null, color)]);
        var read = PythonReader.Read("Ledger", "Ledger.Python", declarations, expected, new Dictionary<string, IReadOnlySet<string>>());
        Assert.AreEqual(expected.Describe(), read.Model.Describe());
        Assert.IsEmpty(read.Unread);
        Assert.AreEqual("Ledger.Python/packages/ledger/src/ledger/book.py(13,5)", read.Locations["Book.Add"]);
        Assert.AreEqual("Ledger.Python/packages/ledger/src/ledger/color.py(5,5)", read.Locations["Color.DarkRed"]);

        // Without the design, a list can change, an int has 32 bits, and T | None = None keeps its None.
        var add = PythonReader.Read("Ledger", "Ledger.Python", declarations, null, new Dictionary<string, IReadOnlySet<string>>()).Model.Types.Single(type => type.Name == "Book").Methods.Single();
        Assert.IsInstanceOfType<MutableListRef>(add.Parameters[0].Type);
        Assert.AreEqual(new BasicRef(BasicType.Int32), add.Returns);
        Assert.IsInstanceOfType<BasicRef>(add.Parameters[1].Type);
        Assert.IsTrue(add.Parameters[1].HasDefault);

        // A type that __init__.py does not give is not public.
        var hidden = declarations with { Files = [declarations.Files[0] with { Items = [init[1], init[2] with { Value = "['Color']" }] }, .. declarations.Files.Skip(1)] };
        Assert.AreEqual("Color", PythonReader.Read("Ledger", "Ledger.Python", hidden, expected, new Dictionary<string, IReadOnlySet<string>>()).Model.Types.Single().Name);

        // A case with a value of its own is read, and its value is listed as unread.
        var valued = declarations with { Files = [.. declarations.Files.Select(file => file.Path.EndsWith("color.py") ? file with { Items = [color[0], color[1] with { Members = [color[1].Members[0] with { Value = "1" }, color[1].Members[1]] }] } : file)] };
        Assert.AreEqual("Color.DarkRed", PythonReader.Read("Ledger", "Ledger.Python", valued, expected, new Dictionary<string, IReadOnlySet<string>>()).Unread.Single().Subject);
    }

    [TestMethod]
    public void OnlyAPythonThatReadsWhatTheTransformerWritesRunsTheReader()
    {
        Assert.IsTrue(PythonReader.Reads("Python 3.15.0"));
        Assert.IsTrue(PythonReader.Reads("Python 3.16.1\n"));
        Assert.IsFalse(PythonReader.Reads("Python 3.14.11"));
        Assert.IsFalse(PythonReader.Reads("Python was not found; run without arguments to install from the Microsoft Store"));
        StringAssert.Contains(PythonReader.Script, $"VERSION = \"{PythonReader.Version}\"");
    }

    [TestMethod]
    public void AFileThatAstCannotParseStopsTheInspection()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        var broken = Code(new() { ["Payments"] = declarations => declarations with { Files = [.. declarations.Files.Select(file => file.Path.EndsWith("payment_adapter.py") ? file with { Error = "(13,9): invalid syntax", Items = null } : file)] } });
        var inspection = Inspect(copy, broken);
        Assert.AreEqual(DesignStatus.Invalid, inspection.Status);
        StringAssert.Contains(Shown(inspection), $"{Adapter}: (13,9): invalid syntax");
        Assert.IsNull(inspection.Token);

        Assert.ThrowsExactly<InvalidDataException>(() => PythonReader.Parse("""{"reader": "0.9.0", "files": []}"""));
    }

    // ---- §4 for Python ----

    [TestMethod]
    public void AProtectedChangeOfPythonIsNotPartOfTheDesign()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Adapter, text => text.ReplaceOnce("    # The state goes here.", "    _attempts: int = 0\n\n    def _remember(self, attempt: int) -> None:\n        self._attempts = attempt"));
        var edited = copy.Snapshot();
        var code = Code(new()
        {
            ["Payments"] = declarations => Change(declarations, "PaymentAdapter", item => item with
            {
                Members = [Field("_attempts", 8, "int") with { Value = "0" }, Function("_remember", 10, "None", new PythonParameter("attempt", 10, 25, "int", "regular", null)), .. item.Members]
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
    public void AFieldOfAContractInPythonGoesBackToTheSystem()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("    attempt: int", "    attempt: str"));
        var code = Code(new()
        {
            ["Contracts"] = declarations => Change(declarations, "RequestPayment", item => item with { Members = [.. item.Members.Select(member => member.Name == "attempt" ? member with { Type = "str" } : member)] })
        });

        var inspection = Inspect(copy, code);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual("RequestPayment.Attempt", finding.Subject);
        Assert.AreEqual(Attempt, finding.Element);
        Assert.AreEqual(Messages, finding.Owner);
        Assert.AreEqual("type-to-type@1.4.0", finding.Rule);
        Assert.AreEqual($"{Request}(7,5)", finding.Location);
        CollectionAssert.Contains(finding.Impact.ToArray(), "uses it: Orders (csharp, rust, typescript)");
        Assert.AreEqual($"{Messages}(11,29): 'Integer' becomes 'String'", inspection.Edits.Single().ToString());
        StringAssert.Matches(inspection.Token, new(@"\Ainspect:payments@python:[0-9a-f]{32}\z"));

        Assert.AreEqual(DesignStatus.Clean, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Root, Messages)), "attribute attempt : String");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy, code).Status, Shown(Inspect(copy, code)));
    }

    [TestMethod]
    public void APublicOperationOfPythonIsARefinementOfItsPlanOnly()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Adapter, text => text.ReplaceOnce("    def process_payment(", "    def refund(self, request: RequestPayment) -> None:\n        raise NotImplementedError\n\n    def process_payment("));
        var code = Code(new()
        {
            ["Payments"] = declarations => Change(declarations, "PaymentAdapter", item => item with
            {
                Members = [.. item.Members, Function("refund", 13, "None", new PythonParameter("request", 13, 22, "RequestPayment", "regular", null))]
            })
        });

        var inspection = Inspect(copy, code);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual("PaymentAdapter.Refund", finding.Subject);
        Assert.AreEqual($"{Adapter}(13,5)", finding.Location);
        Assert.AreEqual(Refinement, finding.Owner);
        Assert.AreEqual("operation-to-refinement@1.4.0", finding.Rule);
        Assert.IsEmpty(inspection.Edits);

        Assert.AreEqual(DesignStatus.Clean, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
        var refinement = File.ReadAllText(Path.Combine(copy.Root, Refinement));
        StringAssert.Contains(refinement, "name=\"refund\"");
        StringAssert.Contains(refinement, "name=\"request\"");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy, code).Status, Shown(Inspect(copy, code)));
        Assert.AreEqual(DesignStatus.Conflict, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
    }

    [TestMethod]
    public void ARenamedFieldOfPythonIsAmbiguous()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("    order_id: str", "    order_ref: str"));
        var edited = copy.Snapshot();
        var code = Code(new()
        {
            ["Contracts"] = declarations => Change(declarations, "RequestPayment", item => item with { Members = [.. item.Members.Select(member => member.Name == "order_id" ? member with { Name = "order_ref" } : member)] })
        });

        var inspection = Inspect(copy, code);
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Ambiguous, finding.Kind, Shown(inspection));
        Assert.AreEqual("RequestPayment.OrderRef", finding.Subject);
        StringAssert.Contains(finding.Message, "OrderId of the design is gone, and OrderRef is new: a rename, or another field?");
        Assert.IsNull(inspection.Token);
        Assert.IsEmpty(inspection.Files);
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    // ---- The reverse rules write what they write from C# ----

    private static ProductCode RequestAttempt(Func<PythonItem, PythonItem> change) => Code(new()
    {
        ["Contracts"] = declarations => Change(declarations, "RequestPayment", item => item with { Members = [.. item.Members.Select(member => member.Name == "attempt" ? change(member) : member)] })
    });

    [TestMethod]
    public void ANewFieldOfAMessageInPythonBecomesAnAttributeOfItsItem()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("    attempt: int\n", "    attempt: int\n    currency: str | None\n"));
        var code = Code(new() { ["Contracts"] = declarations => Change(declarations, "RequestPayment", item => item with { Members = [.. item.Members, Field("currency", 8, "str | None")] }) });
        ReverseRules.NewFieldBecomesAnAttribute(copy, "Payments", code, $"{Request}(8,5)");
    }

    [TestMethod]
    public void AnOptionalValueOrAListInPythonBecomesAMultiplicityOfTheAttribute()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("    attempt: int\n", "    attempt: int | None\n"));
        ReverseRules.OptionalOrListBecomesAMultiplicity(copy, "Payments", RequestAttempt(member => member with { Type = "int | None" }),
            () => copy.Edit(Request, text => text.ReplaceOnce("    attempt: int | None\n", "    attempt: tuple[int, ...]\n")),
            RequestAttempt(member => member with { Type = "tuple[int, ...]" }));
    }

    [TestMethod]
    public void ANewDataclassOfAPlanInPythonBecomesATypeOfItsRefinement()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        const string note = "packages/payments/src/payments/payment_note.py";
        copy.Write($"Payments.Python/{note}", File.ReadAllText(Path.Combine(copy.Root, Request)).Replace("RequestPayment", "PaymentNote"));
        var code = Code(new()
        {
            ["Payments"] = declarations =>
            {
                var request = Fixture("Contracts").Files.Single(file => file.Path.EndsWith("/request_payment.py", StringComparison.Ordinal));
                var package = declarations.Files.Single(file => file.Path.EndsWith("/__init__.py", StringComparison.Ordinal));
                var import = package.Items!.First(item => item.Kind == "import") with { Name = ".payment_note", Names = ["PaymentNote"] };
                return declarations with
                {
                    Files = [.. declarations.Files.Select(file => file == package ? file with
                        {
                            Items = [import, .. file.Items!.Select(item => item is { Kind: "assign", Name: "__all__" } ? item with { Value = item.Value!.Replace("]", ", 'PaymentNote']") } : item)]
                        } : file),
                        request with { Path = note, Items = [.. request.Items!.Select(item => item.Name == "RequestPayment" ? item with { Name = "PaymentNote" } : item)] }]
                };
            }
        });
        ReverseRules.NewValueBecomesATypeOfThePlan(copy, "Payments", code, $"Payments.Python/{note}(5,1)");
    }

    [TestMethod]
    public void ARenameOfPythonThatSomeoneDecidesRenamesTheAttributeAndKeepsItsId()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("    attempt: int\n", "    tries: int\n"));
        ReverseRules.DecidedRenameRenamesTheAttribute(copy, "Payments", RequestAttempt(member => member with { Name = "tries" }));
    }
}
