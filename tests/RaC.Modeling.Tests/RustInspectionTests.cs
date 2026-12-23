using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;
using RaC.Scaffold;
using RaC.Scaffold.Model;
using RaC.Templates.Rust;

namespace RaC.Modeling.Tests;

/// <summary>
/// M5 for Rust: Orders and Contracts are generated in Rust from the designs, then read back with syn. What syn read of the
/// generated crates is a fixture, which these tests change as an edit of the code would; scripts/Test-DesignInspection.ps1
/// -Target rust builds the reader with cargo, checks that it still writes the fixture, then makes the same edits in Rust files.
/// </summary>
[TestClass]
public sealed class RustInspectionTests
{
    private const string Messages = "models/system/SagaMessages.sysml", Refinement = "models/design/Orders.design.uml";
    private const string Attempt = "Contracts.uml#contracts.property.request-payment-attempt";
    private const string Coordinator = "Orders.Rust/crates/orders/src/order_coordinator.rs", Request = "Contracts.Rust/crates/contracts/src/request_payment.rs";

    private static readonly Profile Rust = new ScaffolderBuilder().AddPack<RustPack>().Build().Profile("rust");

    private static Generation Generate(SagaCopy copy) => DesignGenerator.Preview(copy.Load(), "Orders", "rust", Rust, product => product + ".Rust");

    private static (SagaCopy Copy, Dictionary<string, string> Files) Generated()
    {
        var copy = new SagaCopy();
        copy.Accept();
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(Generate(copy).Token!, Generate(copy)).Status);
        return (copy, copy.Snapshot());
    }

    private static RustDeclarations Fixture(string product) =>
        RustReader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Declarations", "rust", $"{product}.declarations.json")));

    /// <summary>What syn read, as the fixture has it, changed for some products as a test says.</summary>
    private static ProductCode Code(Dictionary<string, Func<RustDeclarations, RustDeclarations>>? changes = null) => new("rust", product => product + ".Rust", RustReader.Version, reading =>
    {
        var declarations = Fixture(reading.Product);
        if (changes?.GetValueOrDefault(reading.Product) is { } change) declarations = change(declarations);
        var folder = Path.Combine(reading.Workspace, RustReader.Folder(reading.Product));
        var sources = Directory.EnumerateFiles(folder, "*.rs", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => (Path.GetRelativePath(reading.Workspace, file).Replace('\\', '/'), File.ReadAllText(file))).ToList();
        var read = RustReader.Read(reading.Product, reading.Shown, declarations, reading.Expected, reading.Others);
        return new(new(read.Model, read.Locations, [.. read.Unread.Select(unread => (unread.Location, unread.Subject, unread.Reason))]), sources, read.Errors);
    });

    private static Inspection Inspect(SagaCopy copy, ProductCode? code = null) => DesignInspector.Preview(copy.Load(), "Orders", code ?? Code());

    private static string Shown(Inspection inspection) =>
        string.Join("\n", inspection.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()).Concat(inspection.Findings.Select(finding => finding.ToString())).Append(inspection.Message));

    /// <summary>The declarations with the items of one file changed.</summary>
    private static RustDeclarations Change(RustDeclarations declarations, string file, Func<RustItem, RustItem> change) => declarations with
    {
        Files = [.. declarations.Files.Select(each => each.Path.EndsWith("/" + file, StringComparison.Ordinal) ? each with { Items = each.Items?.Select(change).ToList() } : each)]
    };

    /// <summary>The declarations with a function added to the impl block of a type that implements no trait.</summary>
    private static RustDeclarations AddFunction(RustDeclarations declarations, string file, RustItem function) =>
        Change(declarations, file, item => item is { Kind: "impl", Trait: null } ? item with { Members = [.. item.Members, function] } : item);

    private static RustItem Function(string name, int line, bool isPublic, string? receiver, string? returns, params RustParameter[] parameters) =>
        new() { Name = name, Line = line, Column = isPublic ? 12 : 8, Public = isPublic, Receiver = receiver, Returns = returns, Parameters = parameters, Body = true };

    // ---- What syn gives back is what the designs gave ----

    [TestMethod]
    public void TheRustOfTheDesignsReadsBackAsTheDesigns()
    {
        var designs = Fixtures.SagaDesigns();
        var contracts = UmlToProduct.Project(designs, "contracts").Model!.Product!;
        var orders = UmlToProduct.Project(designs, "orders").Model!.Product!;
        var others = new Dictionary<string, IReadOnlySet<string>> { ["Contracts"] = contracts.Types.Select(type => type.Name).ToHashSet() };

        var read = RustReader.Read("Contracts", "Contracts.Rust", Fixture("Contracts"), contracts, new Dictionary<string, IReadOnlySet<string>>());
        Assert.AreEqual(contracts.Describe(), read.Model.Describe());
        Assert.IsEmpty(read.Unread);
        Assert.AreEqual($"{Request}(4,9)", read.Locations["RequestPayment.Attempt"]);

        read = RustReader.Read("Orders", "Orders.Rust", Fixture("Orders"), orders, others);
        Assert.AreEqual(orders.Describe(), read.Model.Describe());
        Assert.IsEmpty(read.Unread);
        Assert.AreEqual($"{Coordinator}(35,12)", read.Locations["OrderCoordinator.HandlePaymentRejection"]);
        Assert.AreEqual($"{Coordinator}(25,12)", read.Locations["OrderCoordinator.PaymentRetry"]);
    }

    [TestMethod]
    public void GeneratedRustThatNobodyChangedAsksForNothing()
    {
        var (copy, files) = Generated();
        using var _ = copy;
        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
        Assert.IsEmpty(inspection.Findings);
        Assert.IsNull(inspection.Token);
        SagaCopy.AssertSame(files, copy.Snapshot());
        // The generation recorded what each created type agreed with, whatever the name of its file.
        Assert.IsTrue(File.Exists(Path.Combine(copy.Root, "Orders.Rust", DesignAgreement.FileName)));
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Root, "Contracts.Rust", DesignAgreement.FileName)), "request-payment");
    }

    // ---- What Rust loses, the design binds ----

    [TestMethod]
    public void RustSaysLessThanTheDesignAndTheDesignSaysTheRest()
    {
        // A Vec is any list, and a parameter with a default is an Option.
        var expected = new ProductModel("Ledger", [new("Book", TypeShape.Class)
        {
            Constructors = [[]],
            Methods = [new("Add", [new("tags", new MutableListRef(new BasicRef(BasicType.Text))), new("note", new BasicRef(BasicType.Text)) { HasDefault = true }], new BasicRef(BasicType.Int64))]
        }]);
        RustItem[] lib = [new() { Kind = "mod", Name = "book", Line = 1, Column = 5 }, new() { Kind = "use", Name = "book::Book", Line = 3, Column = 1, Public = true, Paths = ["book::Book"] }];
        RustItem[] book =
        [
            new() { Kind = "struct", Name = "Book", Line = 2, Column = 12, Public = true, Shape = "named" },
            new()
            {
                Kind = "impl", Name = "Book", Line = 6, Column = 6, Public = true, Members =
                [
                    Function("new", 7, true, null, "Self"),
                    Function("add", 11, true, "&mut self", "i64", new("tags", 11, 29, "Vec<String>"), new("note", 11, 48, "Option<&str>"))
                ]
            }
        ];
        var declarations = new RustDeclarations(RustReader.Version, [new("crates/ledger/src/book.rs", null, book), new("crates/ledger/src/lib.rs", null, lib)]);
        var read = RustReader.Read("Ledger", "Ledger.Rust", declarations, expected, new Dictionary<string, IReadOnlySet<string>>());
        Assert.AreEqual(expected.Describe(), read.Model.Describe());
        Assert.AreEqual("Ledger.Rust/crates/ledger/src/book.rs(11,12)", read.Locations["Book.Add"]);

        // Without the design, a Vec is a list, and an Option is an optional value.
        var add = RustReader.Read("Ledger", "Ledger.Rust", declarations, null, new Dictionary<string, IReadOnlySet<string>>()).Model.Types.Single().Methods.Single();
        Assert.IsInstanceOfType<ListRef>(add.Parameters[0].Type);
        Assert.IsInstanceOfType<OptionalRef>(add.Parameters[1].Type);
        Assert.IsFalse(add.Parameters[1].HasDefault);

        // A type that lib.rs does not give is not public, however pub it is.
        var hidden = declarations with { Files = [declarations.Files[0], declarations.Files[1] with { Items = [lib[0]] }] };
        Assert.IsEmpty(RustReader.Read("Ledger", "Ledger.Rust", hidden, expected, new Dictionary<string, IReadOnlySet<string>>()).Model.Types);
    }

    [TestMethod]
    public void AFileThatSynCannotParseStopsTheInspection()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        var broken = Code(new() { ["Orders"] = declarations => declarations with { Files = [.. declarations.Files.Select(file => file.Path.EndsWith("order_coordinator.rs") ? file with { Error = "(36,9): expected `;`", Items = null } : file)] } });
        var inspection = Inspect(copy, broken);
        Assert.AreEqual(DesignStatus.Invalid, inspection.Status);
        StringAssert.Contains(Shown(inspection), $"{Coordinator}: (36,9): expected `;`");
        Assert.IsNull(inspection.Token);

        Assert.ThrowsExactly<InvalidDataException>(() => RustReader.Parse("""{"reader": "0.9.0", "files": []}"""));
    }

    // ---- §4 for Rust ----

    [TestMethod]
    public void APrivateChangeOfRustIsNotPartOfTheDesign()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Coordinator, text => text.ReplaceOnce("    // The state goes here.", "    attempts: std::collections::HashMap<String, i32>,")
            .ReplaceOnce("impl OrderCoordinator {\n", "impl OrderCoordinator {\n    fn remember(&mut self, order_id: &str, attempt: i32) {\n        self.attempts.insert(order_id.to_owned(), attempt);\n    }\n\n"));
        var edited = copy.Snapshot();
        var code = Code(new()
        {
            ["Orders"] = declarations => AddFunction(Change(declarations, "order_coordinator.rs", item => item.Kind == "struct"
                    ? item with { Fields = [new("attempts", 10, 5, false, "std::collections::HashMap<String, i32>", null)] } : item),
                "order_coordinator.rs", Function("remember", 14, false, "&mut self", null, new("order_id", 14, 30, "&str"), new("attempt", 14, 46, "i32")))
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
    public void AFieldOfAContractInRustGoesBackToTheSystem()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("pub attempt: i32", "pub attempt: String"));
        var code = Code(new()
        {
            ["Contracts"] = declarations => Change(declarations, "request_payment.rs", item => item with { Fields = [.. item.Fields.Select(field => field.Name == "attempt" ? field with { Type = "String" } : field)] })
        });

        var inspection = Inspect(copy, code);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual("RequestPayment.Attempt", finding.Subject);
        Assert.AreEqual(Attempt, finding.Element);
        Assert.AreEqual(Messages, finding.Owner);
        Assert.AreEqual("type-to-type@1.4.0", finding.Rule);
        Assert.AreEqual($"{Request}(4,9)", finding.Location);
        CollectionAssert.Contains(finding.Impact.ToArray(), "uses it: Payments (php, powershell, python)");
        Assert.AreEqual($"{Messages}(11,29): 'Integer' becomes 'String'", inspection.Edits.Single().ToString());
        StringAssert.Matches(inspection.Token, new(@"\Ainspect:orders@rust:[0-9a-f]{32}\z"));

        Assert.AreEqual(DesignStatus.Clean, DesignInspector.Apply(copy.Manifest, inspection.Token!, code).Status);
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Root, Messages)), "attribute attempt : String");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy, code).Status, Shown(Inspect(copy, code)));
    }

    [TestMethod]
    public void APublicOperationOfRustIsARefinementOfItsPlanOnly()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Coordinator, text => text.ReplaceOnce("    /// SAGA:OP-HANDLE\n", "    pub fn cancel(&mut self, order_id: &str) {\n        let _ = order_id;\n        todo!()\n    }\n\n    /// SAGA:OP-HANDLE\n"));
        var code = Code(new() { ["Orders"] = declarations => AddFunction(declarations, "order_coordinator.rs", Function("cancel", 35, true, "&mut self", null, new RustParameter("order_id", 35, 30, "&str"))) });

        var inspection = Inspect(copy, code);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual("OrderCoordinator.Cancel", finding.Subject);
        Assert.AreEqual($"{Coordinator}(35,12)", finding.Location);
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
    public void ARenamedFieldOfRustIsAmbiguous()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("pub order_id: String", "pub order_ref: String"));
        var edited = copy.Snapshot();
        var code = Code(new()
        {
            ["Contracts"] = declarations => Change(declarations, "request_payment.rs", item => item with { Fields = [.. item.Fields.Select(field => field.Name == "order_id" ? field with { Name = "order_ref" } : field)] })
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

    private static ProductCode RequestAttempt(Func<RustField, RustField> change) => Code(new()
    {
        ["Contracts"] = declarations => Change(declarations, "request_payment.rs", item => item with { Fields = [.. item.Fields.Select(field => field.Name == "attempt" ? change(field) : field)] })
    });

    [TestMethod]
    public void ANewFieldOfAMessageInRustBecomesAnAttributeOfItsItem()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("    pub attempt: i32,\n", "    pub attempt: i32,\n    pub currency: Option<String>,\n"));
        var code = Code(new() { ["Contracts"] = declarations => Change(declarations, "request_payment.rs", item => item with { Fields = [.. item.Fields, new("currency", 5, 9, true, "Option<String>", null)] }) });
        ReverseRules.NewFieldBecomesAnAttribute(copy, "Orders", code, $"{Request}(5,9)");
    }

    [TestMethod]
    public void AnOptionalValueOrAListInRustBecomesAMultiplicityOfTheAttribute()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("pub attempt: i32", "pub attempt: Option<i32>"));
        ReverseRules.OptionalOrListBecomesAMultiplicity(copy, "Orders", RequestAttempt(field => field with { Type = "Option<i32>" }),
            () => copy.Edit(Request, text => text.ReplaceOnce("pub attempt: Option<i32>", "pub attempt: Vec<i32>")),
            RequestAttempt(field => field with { Type = "Vec<i32>" }));
    }

    [TestMethod]
    public void ANewStructOfAPlanInRustBecomesATypeOfItsRefinement()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        const string note = "crates/orders/src/payment_note.rs";
        copy.Write($"Orders.Rust/{note}", File.ReadAllText(Path.Combine(copy.Root, Request)).Replace("RequestPayment", "PaymentNote"));
        copy.Edit("Orders.Rust/crates/orders/src/lib.rs", text => text + "mod payment_note;\npub use payment_note::PaymentNote;\n");
        var code = Code(new()
        {
            ["Orders"] = declarations =>
            {
                var request = Fixture("Contracts").Files.Single(file => file.Path.EndsWith("/request_payment.rs", StringComparison.Ordinal));
                var library = declarations.Files.Single(file => file.Path.EndsWith("/lib.rs", StringComparison.Ordinal));
                var module = library.Items!.First(item => item.Kind == "mod") with { Name = "payment_note" };
                var use = library.Items!.First(item => item.Kind == "use") with { Name = "payment_note::PaymentNote", Paths = ["payment_note::PaymentNote"] };
                return declarations with
                {
                    Files = [.. declarations.Files.Select(file => file == library ? file with { Items = [.. file.Items!, module, use] } : file),
                        request with { Path = note, Items = [.. request.Items!.Select(item => item.Name == "RequestPayment" ? item with { Name = "PaymentNote" } : item)] }]
                };
            }
        });
        ReverseRules.NewValueBecomesATypeOfThePlan(copy, "Orders", code, $"Orders.Rust/{note}(2,12)");
    }

    [TestMethod]
    public void ARenameOfRustThatSomeoneDecidesRenamesTheAttributeAndKeepsItsId()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Request, text => text.ReplaceOnce("pub attempt: i32", "pub tries: i32"));
        ReverseRules.DecidedRenameRenamesTheAttribute(copy, "Orders", RequestAttempt(field => field with { Name = "tries" }));
    }
}
