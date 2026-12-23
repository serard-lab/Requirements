using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;
using RaC.Scaffold;
using RaC.Scaffold.Model;
using RaC.Templates.TypeScript;

namespace RaC.Modeling.Tests;

/// <summary>
/// M5 for TypeScript: Orders and Contracts are generated in TypeScript from the designs, then read back with TypeScript's
/// own parser. What the parser read of the generated packages is a fixture, which these tests change as an edit of the
/// code would; scripts/Test-DesignInspection.ps1 -Target typescript runs declarations.mjs, checks that it still writes the
/// fixture, then makes the same edits in TypeScript files.
/// </summary>
[TestClass]
public sealed class TypeScriptInspectionTests
{
    private const string Messages = "models/system/SagaMessages.sysml", Refinement = "models/design/Orders.design.uml";
    private const string Attempt = "Contracts.uml#contracts.property.request-payment-attempt";
    private const string Coordinator = "Orders.TypeScript/packages/orders/src/order-coordinator.ts", Request = "Contracts.TypeScript/packages/contracts/src/request-payment.ts";

    private static readonly Profile TypeScript = new ScaffolderBuilder().AddPack<TypeScriptPack>().Build().Profile("typescript");

    private static Generation Generate(SagaCopy copy) => DesignGenerator.Preview(copy.Load(), "Orders", "typescript", TypeScript, product => product + ".TypeScript");

    private static (SagaCopy Copy, Dictionary<string, string> Files) Generated()
    {
        var copy = new SagaCopy();
        copy.Accept();
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(Generate(copy).Token!, Generate(copy)).Status);
        return (copy, copy.Snapshot());
    }

    private static TypeScriptDeclarations Fixture(string product) =>
        TypeScriptReader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Declarations", "typescript", $"{product}.declarations.json")));

    /// <summary>What the parser read, as the fixture has it, changed for some products as a test says.</summary>
    private static ProductCode Code(Dictionary<string, Func<TypeScriptDeclarations, TypeScriptDeclarations>>? changes = null) => new("typescript", product => product + ".TypeScript", TypeScriptReader.Version, reading =>
    {
        var declarations = Fixture(reading.Product);
        if (changes?.GetValueOrDefault(reading.Product) is { } change) declarations = change(declarations);
        var folder = Path.Combine(reading.Workspace, TypeScriptReader.Folder(reading.Product));
        var sources = Directory.EnumerateFiles(folder, "*.ts", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => (Path.GetRelativePath(reading.Workspace, file).Replace('\\', '/'), File.ReadAllText(file))).ToList();
        var read = TypeScriptReader.Read(reading.Product, reading.Shown, declarations, reading.Expected, reading.Others);
        return new(new(read.Model, read.Locations, [.. read.Unread.Select(unread => (unread.Location, unread.Subject, unread.Reason))]), sources, read.Errors);
    });

    private static Inspection Inspect(SagaCopy copy, ProductCode? code = null) => DesignInspector.Preview(copy.Load(), "Orders", code ?? Code());

    private static string Shown(Inspection inspection) =>
        string.Join("\n", inspection.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()).Concat(inspection.Findings.Select(finding => finding.ToString())).Append(inspection.Message));

    /// <summary>The declarations with one class changed.</summary>
    private static TypeScriptDeclarations Change(TypeScriptDeclarations declarations, string type, Func<TypeScriptItem, TypeScriptItem> change) => declarations with
    {
        Files = [.. declarations.Files.Select(file => file with { Items = file.Items?.Select(item => item is { Kind: "class" } && item.Name == type ? change(item) : item).ToList() })]
    };

    private static TypeScriptItem Method(string name, int line, string? returns, params TypeScriptParameter[] parameters) =>
        new() { Kind = "method", Name = name, Line = line, Column = 3, Returns = returns, Parameters = parameters, Body = true };

    private static TypeScriptParameter Parameter(string name, int line, int column, string type, bool optional = false) => new(name, line, column, type, optional, false, null);

    // ---- What TypeScript's parser gives back is what the designs gave ----

    [TestMethod]
    public void TheTypeScriptOfTheDesignsReadsBackAsTheDesigns()
    {
        var designs = Fixtures.SagaDesigns();
        var contracts = UmlToProduct.Project(designs, "contracts").Model!.Product!;
        var orders = UmlToProduct.Project(designs, "orders").Model!.Product!;
        var others = new Dictionary<string, IReadOnlySet<string>> { ["Contracts"] = contracts.Types.Select(type => type.Name).ToHashSet() };

        var read = TypeScriptReader.Read("Contracts", "Contracts.TypeScript", Fixture("Contracts"), contracts, new Dictionary<string, IReadOnlySet<string>>());
        Assert.AreEqual(contracts.Describe(), read.Model.Describe());
        Assert.IsEmpty(read.Unread);
        Assert.IsEmpty(read.Errors);
        Assert.AreEqual($"{Request}(3,12)", read.Locations["RequestPayment.Attempt"]);

        read = TypeScriptReader.Read("Orders", "Orders.TypeScript", Fixture("Orders"), orders, others);
        Assert.AreEqual(orders.Describe(), read.Model.Describe());
        Assert.IsEmpty(read.Unread);
        Assert.AreEqual($"{Coordinator}(32,3)", read.Locations["OrderCoordinator.HandlePaymentRejection"]);
        Assert.AreEqual($"{Coordinator}(22,7)", read.Locations["OrderCoordinator.PaymentRetry"]);
        Assert.AreEqual("SAGA:OP-HANDLE", read.Model.Types.Single(type => type.Name == "OrderCoordinator").Methods.Single(method => method.Name == "HandlePaymentRejection").Operation);
    }

    [TestMethod]
    public void GeneratedTypeScriptThatNobodyChangedAsksForNothing()
    {
        var (copy, files) = Generated();
        using var _ = copy;
        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
        Assert.IsEmpty(inspection.Findings);
        Assert.IsNull(inspection.Token);
        SagaCopy.AssertSame(files, copy.Snapshot());
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Root, "Contracts.TypeScript", DesignAgreement.FileName)), "request-payment");
    }

    // ---- What TypeScript loses, the design binds ----

    [TestMethod]
    public void TypeScriptSaysLessThanTheDesignAndTheDesignSaysTheRest()
    {
        // A bigint is an Int64, an array the list of the design, and an optional parameter one with a default.
        var expected = new ProductModel("Ledger",
        [
            new("Book", TypeShape.Class)
            {
                Constructors = [[]],
                Properties = [new("Title", new BasicRef(BasicType.Text), PropertyAccess.Write)],
                Methods = [new("Add", [new("tags", new MutableListRef(new BasicRef(BasicType.Text))), new("note", new BasicRef(BasicType.Text)) { HasDefault = true }], new BasicRef(BasicType.Int64))]
            },
            new("Color", TypeShape.Enum) { Cases = ["DarkRed", "Blue"] },
            new("Entry", TypeShape.Record) { Fields = [new("Amount", new BasicRef(BasicType.Int32))] }
        ]);
        TypeScriptItem[] index =
        [
            new() { Kind = "export", Name = "./book.ts", Line = 1, Column = 1, Names = ["Book"] },
            new() { Kind = "export", Name = "./color.ts", Line = 2, Column = 1, Names = ["Color"] },
            new() { Kind = "export", Name = "./entry.ts", Line = 3, Column = 1, Names = ["Entry"] }
        ];
        TypeScriptItem[] book =
        [
            new()
            {
                Kind = "class", Name = "Book", Line = 1, Column = 14, Exported = true, Modifiers = ["export"], Members =
                [
                    new() { Kind = "get", Name = "title", Line = 4, Column = 7, Returns = "string", Body = true },
                    new() { Kind = "set", Name = "title", Line = 8, Column = 7, Parameters = [Parameter("title", 8, 13, "string")], Body = true },
                    Method("add", 12, "bigint", Parameter("tags", 12, 7, "string[]"), Parameter("note", 12, 23, "string", optional: true)),
                    Method("remember", 16, "void") with { Modifiers = ["private"] }
                ]
            }
        ];
        TypeScriptItem[] color =
        [
            new()
            {
                Kind = "variable", Name = "Color", Line = 1, Column = 14, Exported = true, Constant = true, AsConst = true,
                Entries = [new() { Name = "DarkRed", Line = 2, Column = 3, Value = "\"DarkRed\"" }, new() { Name = "Blue", Line = 3, Column = 3, Value = "\"Blue\"" }]
            },
            new() { Kind = "type", Name = "Color", Line = 6, Column = 13, Exported = true, Type = "(typeof Color)[keyof typeof Color]" }
        ];
        TypeScriptItem[] entry =
        [
            new()
            {
                Kind = "class", Name = "Entry", Line = 1, Column = 14, Exported = true, Members =
                [
                    new() { Kind = "property", Name = "amount", Line = 2, Column = 12, Modifiers = ["readonly"], Type = "number" },
                    new() { Kind = "constructor", Name = "constructor", Line = 4, Column = 3, Parameters = [Parameter("amount", 4, 15, "number")], Body = true }
                ]
            }
        ];
        const string root = "packages/ledger/src/";
        var declarations = new TypeScriptDeclarations(TypeScriptReader.Version,
            [new(root + "book.ts", null, book), new(root + "color.ts", null, color), new(root + "entry.ts", null, entry), new(root + "index.ts", null, index)]);
        var read = TypeScriptReader.Read("Ledger", "Ledger.TypeScript", declarations, expected, new Dictionary<string, IReadOnlySet<string>>());
        Assert.AreEqual(expected.Describe(), read.Model.Describe());
        Assert.IsEmpty(read.Unread);
        Assert.AreEqual("Ledger.TypeScript/packages/ledger/src/book.ts(12,3)", read.Locations["Book.Add"]);
        Assert.AreEqual("Ledger.TypeScript/packages/ledger/src/color.ts(2,3)", read.Locations["Color.DarkRed"]);

        // Without the design, a number is a Real, an array can change, and a class of fields that its constructor sets is a value.
        var free = TypeScriptReader.Read("Ledger", "Ledger.TypeScript", declarations, null, new Dictionary<string, IReadOnlySet<string>>()).Model;
        var add = free.Types.Single(type => type.Name == "Book").Methods.Single();
        Assert.IsInstanceOfType<MutableListRef>(add.Parameters[0].Type);
        Assert.IsTrue(add.Parameters[1].HasDefault);
        var value = free.Types.Single(type => type.Name == "Entry");
        Assert.AreEqual(TypeShape.Record, value.Shape);
        Assert.AreEqual(new BasicRef(BasicType.Float64), value.Fields.Single().Type);
        Assert.IsEmpty(value.Constructors);

        // A type that index.ts does not export is not public.
        var hidden = declarations with { Files = [.. declarations.Files.Select(file => file.Path.EndsWith("index.ts") ? file with { Items = [index[1]] } : file)] };
        Assert.AreEqual("Color", TypeScriptReader.Read("Ledger", "Ledger.TypeScript", hidden, expected, new Dictionary<string, IReadOnlySet<string>>()).Model.Types.Single().Name);
    }

    [TestMethod]
    public void TheParserIsTheOneThatTheLockFilePins()
    {
        Assert.AreEqual("6.0.3", TypeScriptReader.Parser);
        StringAssert.Contains(TypeScriptReader.Program.Single(file => file.Path == TypeScriptReader.ScriptName).Text, $"const VERSION = \"{TypeScriptReader.Version}\"");
        StringAssert.Contains(TypeScriptReader.Program.Single(file => file.Path == "package.json").Text, "\"typescript\": \"6.0.3\"");
    }

    [TestMethod]
    public void AFileThatTypeScriptCannotParseStopsTheInspection()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        var broken = Code(new() { ["Orders"] = declarations => declarations with { Files = [.. declarations.Files.Select(file => file.Path.EndsWith("order-coordinator.ts") ? file with { Error = "(33,5): '}' expected.", Items = null } : file)] } });
        var inspection = Inspect(copy, broken);
        Assert.AreEqual(DesignStatus.Invalid, inspection.Status);
        StringAssert.Contains(Shown(inspection), $"{Coordinator}: (33,5): '}}' expected.");
        Assert.IsNull(inspection.Token);

        Assert.ThrowsExactly<InvalidDataException>(() => TypeScriptReader.Parse("""{"reader": "0.9.0", "files": []}"""));
    }

    // ---- §4 for TypeScript ----

    [TestMethod]
    public void APrivateChangeOfTypeScriptIsNotPartOfTheDesign()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Coordinator, text => text.ReplaceOnce("  // The state goes here.", "  #attempts = new Map<string, number>();\n\n  #remember(orderId: string, attempt: number): void {\n    this.#attempts.set(orderId, attempt);\n  }"));
        var edited = copy.Snapshot();
        var code = Code(new()
        {
            ["Orders"] = declarations => Change(declarations, "OrderCoordinator", item => item with
            {
                Members = [new() { Kind = "property", Name = "#attempts", Line = 9, Column = 3, Value = "new Map<string, number>()" },
                    Method("#remember", 11, "void", Parameter("orderId", 11, 13, "string"), Parameter("attempt", 11, 30, "number")), .. item.Members]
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
    public void AFieldOfAContractInTypeScriptGoesBackToTheSystem()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("  readonly attempt: number;", "  readonly attempt: string;"));
        var code = Code(new()
        {
            ["Contracts"] = declarations => Change(declarations, "RequestPayment", item => item with { Members = [.. item.Members.Select(member => member is { Kind: "property", Name: "attempt" } ? member with { Type = "string" } : member)] })
        });

        var inspection = Inspect(copy, code);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual("RequestPayment.Attempt", finding.Subject);
        Assert.AreEqual(Attempt, finding.Element);
        Assert.AreEqual(Messages, finding.Owner);
        Assert.AreEqual("type-to-type@1.4.0", finding.Rule);
        Assert.AreEqual($"{Request}(3,12)", finding.Location);
        CollectionAssert.Contains(finding.Impact.ToArray(), "uses it: Payments (php, powershell, python)");
        Assert.AreEqual($"{Messages}(11,29): 'Integer' becomes 'String'", inspection.Edits.Single().ToString());
        StringAssert.Matches(inspection.Token, new(@"\Ainspect:orders@typescript:[0-9a-f]{32}\z"));

        Assert.AreEqual(DesignStatus.Clean, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Root, Messages)), "attribute attempt : String");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy, code).Status, Shown(Inspect(copy, code)));
    }

    [TestMethod]
    public void APublicOperationOfTypeScriptIsARefinementOfItsPlanOnly()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Coordinator, text => text.ReplaceOnce("  /** SAGA:OP-HANDLE */", "  cancel(orderId: string): void {\n    void orderId;\n    throw new Error(\"Not yet implemented\");\n  }\n\n  /** SAGA:OP-HANDLE */"));
        var code = Code(new() { ["Orders"] = declarations => Change(declarations, "OrderCoordinator", item => item with { Members = [.. item.Members, Method("cancel", 31, "void", Parameter("orderId", 31, 10, "string"))] }) });

        var inspection = Inspect(copy, code);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual("OrderCoordinator.Cancel", finding.Subject);
        Assert.AreEqual($"{Coordinator}(31,3)", finding.Location);
        Assert.AreEqual(Refinement, finding.Owner);
        Assert.AreEqual("operation-to-refinement@1.4.0", finding.Rule);
        Assert.IsEmpty(inspection.Edits);

        Assert.AreEqual(DesignStatus.Clean, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
        var refinement = File.ReadAllText(Path.Combine(copy.Root, Refinement));
        StringAssert.Contains(refinement, "name=\"cancel\"");
        StringAssert.Contains(refinement, "name=\"orderId\"");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy, code).Status, Shown(Inspect(copy, code)));
        Assert.AreEqual(DesignStatus.Conflict, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
    }

    [TestMethod]
    public void ARenamedFieldOfTypeScriptIsAmbiguous()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("  readonly orderId: string;", "  readonly orderRef: string;")
            .ReplaceOnce("constructor(orderId: string", "constructor(orderRef: string").ReplaceOnce("this.orderId = orderId;", "this.orderRef = orderRef;"));
        var edited = copy.Snapshot();
        var code = Code(new()
        {
            ["Contracts"] = declarations => Change(declarations, "RequestPayment", item => item with
            {
                Members = [.. item.Members.Select(member => member switch
                {
                    { Kind: "property", Name: "orderId" } => member with { Name = "orderRef" },
                    { Kind: "constructor" } => member with { Parameters = [.. member.Parameters.Select(parameter => parameter.Name == "orderId" ? parameter with { Name = "orderRef" } : parameter)] },
                    _ => member
                })]
            })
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

    /// <summary>The declarations with the property attempt of RequestPayment, and the parameter of its constructor, changed.</summary>
    private static ProductCode RequestAttempt(string name, string type) => Code(new()
    {
        ["Contracts"] = declarations => Change(declarations, "RequestPayment", item => item with
        {
            Members = [.. item.Members.Select(member => member switch
            {
                { Kind: "property", Name: "attempt" } => member with { Name = name, Type = type },
                { Kind: "constructor" } => member with { Parameters = [.. member.Parameters.Select(parameter => parameter.Name == "attempt" ? parameter with { Name = name, Type = type } : parameter)] },
                _ => member
            })]
        })
    });

    [TestMethod]
    public void ANewFieldOfAMessageInTypeScriptBecomesAnAttributeOfItsItem()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("  readonly attempt: number;\n", "  readonly attempt: number;\n  readonly currency: string | undefined;\n")
            .ReplaceOnce("attempt: number)", "attempt: number, currency: string | undefined)").ReplaceOnce("this.attempt = attempt;", "this.attempt = attempt;\n    this.currency = currency;"));
        var code = Code(new()
        {
            ["Contracts"] = declarations => Change(declarations, "RequestPayment", item => item with
            {
                Members = [.. item.Members.SelectMany<TypeScriptItem, TypeScriptItem>(member => member switch
                {
                    { Kind: "property", Name: "attempt" } => [member, member with { Name = "currency", Line = 4, Type = "string | undefined" }],
                    { Kind: "constructor" } => [member with { Line = 6, Parameters = [.. member.Parameters, Parameter("currency", 6, 49, "string | undefined")] }],
                    _ => [member]
                })]
            })
        });
        ReverseRules.NewFieldBecomesAnAttribute(copy, "Orders", code, $"{Request}(4,12)");
    }

    [TestMethod]
    public void AnOptionalValueOrAListInTypeScriptBecomesAMultiplicityOfTheAttribute()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("  readonly attempt: number;", "  readonly attempt: number | undefined;").ReplaceOnce("attempt: number)", "attempt: number | undefined)"));
        ReverseRules.OptionalOrListBecomesAMultiplicity(copy, "Orders", RequestAttempt("attempt", "number | undefined"),
            () => copy.Edit(Request, text => text.ReplaceOnce("  readonly attempt: number | undefined;", "  readonly attempt: readonly number[];").ReplaceOnce("attempt: number | undefined)", "attempt: readonly number[])")),
            RequestAttempt("attempt", "readonly number[]"));
    }

    [TestMethod]
    public void ANewClassOfValuesOfAPlanInTypeScriptBecomesATypeOfItsRefinement()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        const string note = "packages/orders/src/payment-note.ts";
        copy.Write($"Orders.TypeScript/{note}", File.ReadAllText(Path.Combine(copy.Root, Request)).Replace("RequestPayment", "PaymentNote"));
        copy.Edit("Orders.TypeScript/packages/orders/src/index.ts", text => text + "export { PaymentNote } from \"./payment-note.ts\";\n");
        var code = Code(new()
        {
            ["Orders"] = declarations =>
            {
                var request = Fixture("Contracts").Files.Single(file => file.Path.EndsWith("/request-payment.ts", StringComparison.Ordinal));
                var exported = declarations.Files.Single(file => file.Path.EndsWith("/index.ts", StringComparison.Ordinal));
                var export = exported.Items!.First(item => item.Kind == "export") with { Name = "./payment-note.ts", Line = exported.Items!.Count + 1, Names = ["PaymentNote"] };
                return declarations with
                {
                    Files = [.. declarations.Files.Select(file => file == exported ? file with { Items = [.. file.Items!, export] } : file),
                        request with { Path = note, Items = [.. request.Items!.Select(item => item.Name == "RequestPayment" ? item with { Name = "PaymentNote" } : item)] }]
                };
            }
        });
        // A number is a Real when no design says that it is an Integer.
        ReverseRules.NewValueBecomesATypeOfThePlan(copy, "Orders", code, $"Orders.TypeScript/{note}(1,14)", "Real");
    }

    [TestMethod]
    public void ARenameOfTypeScriptThatSomeoneDecidesRenamesTheAttributeAndKeepsItsId()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("  readonly attempt: number;", "  readonly tries: number;")
            .ReplaceOnce("attempt: number)", "tries: number)").ReplaceOnce("this.attempt = attempt;", "this.tries = tries;"));
        ReverseRules.DecidedRenameRenamesTheAttribute(copy, "Orders", RequestAttempt("tries", "number"));
    }
}
