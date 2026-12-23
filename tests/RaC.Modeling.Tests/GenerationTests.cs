using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Templates.CSharp;
using RaC.Templates.CSharp.CSharp15.Product;

namespace RaC.Modeling.Tests;

/// <summary>
/// From an accepted design to a product in C#. No C# of a product is an input: the products are derived from the UML
/// designs, written by the C# pack, compiled, and read back as the models that they were written from.
/// </summary>
[TestClass]
public sealed class GenerationTests
{
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static ScaffoldModel Product(DesignSet designs, string unit)
    {
        var (model, problems) = UmlToProduct.Derive(designs, unit);
        Assert.AreEqual("", string.Join("\n", problems));
        return model!;
    }

    private static Generation Preview(SagaCopy copy, string plan = "Orders", string target = "csharp", string? output = null) =>
        DesignGenerator.Preview(copy.Load(), plan, target, new CSharp15ProductProfile(), product => product + CSharpTransformer.Suffix, output);

    // ---- The design as a product model ----

    [TestMethod]
    public void ASharedPackageGivesAProductOfValues()
    {
        var model = Product(Fixtures.SagaDesigns(), "contracts");
        Assert.AreEqual("""
            product Contracts

            record PaymentRejected
              field OrderId: text
              field EventId: text
              field Attempt: int32

            record RequestPayment
              field OrderId: text
              field Attempt: int32

            """.ReplaceLineEndings("\n"), model.Product!.Describe());
        // Nothing of the system is verified by the package alone.
        Assert.AreEqual("CONTRACTS", model.Id);
        Assert.IsEmpty(model.Criteria);
        Assert.AreEqual(UmlToProduct.InitialVersion, model.Product.Version);
    }

    [TestMethod]
    public void APlanGivesItsComponentAsAClassWithItsContracts()
    {
        var model = Product(Fixtures.SagaDesigns(), "orders");
        // The component implements what its ports provide, and is given what they require. The operation that the system
        // binds keeps its ID: SAGA:OP-HANDLE is what a specification of Orders refers to.
        Assert.AreEqual("""
            product Orders uses Contracts

            class OrderCoordinator : PaymentPortInput
              new(paymentRetry: bool, payment: PaymentPortOutput, stock: StockPortOutput)
              read PaymentRetry: bool
              Rejected(message: PaymentRejected)
              HandlePaymentRejection(rejection: PaymentRejected): RejectionOutcome  [SAGA:OP-HANDLE]

            interface PaymentPortInput
              Rejected(message: PaymentRejected)

            interface PaymentPortOutput
              Request(message: RequestPayment)

            enum RejectionOutcome
              Retried
              Released
              Ignored

            record ReleaseStock
              field OrderId: text

            interface StockPortOutput
              Release(message: ReleaseStock)

            """.ReplaceLineEndings("\n"), model.Product!.Describe());
        // The plan binds the version of the package that it imports.
        CollectionAssert.AreEqual(new[] { "Contracts" }, model.Product.Dependencies.ToArray());
        Assert.AreEqual(UmlToProduct.InitialVersion, model.Product.DependencyVersions["Contracts"]);
    }

    [TestMethod]
    public void TheVerificationCasesOfAPlanArePendingChecks()
    {
        var model = Product(Fixtures.SagaDesigns(), "orders");
        // The qualified ID of the check is the one of the verification case in the system: SAGA:AC-RETRY-001.
        Assert.AreEqual("SAGA", model.Id);
        CollectionAssert.AreEqual(new[] { "AC-RETRY-001", "AC-RETRY-002" }, model.Criteria.Select(criterion => criterion.LocalId).ToArray());
        var criterion = model.Criteria[0];
        Assert.AreEqual(CriterionKind.Planned, criterion.Kind);
        Assert.AreEqual("The first rejection is delivered twice with retry enabled: one retry, and no release or cancellation.", criterion.How);
        StringAssert.Contains(criterion.Missing, "SAGA:REQ-006");

        // Payments realizes another requirement: it gets only the check of that one.
        var payments = Product(Fixtures.SagaDesigns(), "payments");
        Assert.AreEqual("SAGA", payments.Id);
        var rejection = payments.Criteria.Single();
        Assert.AreEqual("AC-REJECT-001", rejection.LocalId);
        StringAssert.Contains(rejection.Missing, "SAGA:REQ-013");
        Assert.AreEqual("""
            product Payments uses Contracts

            class PaymentAdapter : PaymentPortInput
              new(orders: PaymentPortOutput)
              ProcessPayment(request: RequestPayment)

            interface PaymentPortInput
              ProcessPayment(request: RequestPayment)

            interface PaymentPortOutput
              Rejected(message: PaymentRejected)

            """.ReplaceLineEndings("\n"), payments.Product!.Describe());
    }

    [TestMethod]
    public void AComponentAloneSuppliesNoClass()
    {
        // Without a reviewed realization, nothing says which class has the operations of the component.
        var designs = Fixtures.SagaDesigns(manifest: text => text.ReplaceOnce("    targets: [csharp, rust, typescript]\n    realization: component\n", "    targets: [csharp, rust, typescript]\n"));
        var (model, problems) = UmlToProduct.Derive(designs, "orders");
        Assert.IsNull(model);
        CollectionAssert.AreEqual(new[] { "no-realization" }, problems.Errors());
        StringAssert.Contains(problems[0].Message, "OrderCoordinator");
        StringAssert.Contains(problems[0].Resolution, "realization: component");
        // The package has no component: it is still a product.
        Assert.IsNotNull(UmlToProduct.Derive(designs, "contracts").Model);

        var (none, unknown) = UmlToProduct.Derive(designs, "billing");
        Assert.IsNull(none);
        CollectionAssert.AreEqual(new[] { "unknown-unit" }, unknown.Errors());
    }

    // ---- The product as C# ----

    /// <summary>
    /// What the C# pack writes for each design compiles like a project of the workspace, the plans against the package, and
    /// the compiled assemblies give back the models: names, signatures, typed fields, literals and the bound operation.
    /// </summary>
    [TestMethod]
    public void TheProductsCompileAndAreReadBackAsTheirModels()
    {
        var designs = Fixtures.SagaDesigns();
        var contracts = Product(designs, "contracts").Product!;
        var package = Compile(contracts, []);
        Assert.AreEqual(contracts.Describe(), ReadBack(contracts, [package]).Describe());
        foreach (var plan in new[] { "orders", "payments" })
        {
            var product = Product(designs, plan).Product!;
            var image = Compile(product, [MetadataReference.CreateFromImage(package)]);
            Assert.AreEqual(product.Describe(), ReadBack(product, [package, image]).Describe());
        }
    }

    [TestMethod]
    public void AWorkspaceHoldsTheProductItsPackageReferenceAndItsFailingCheck()
    {
        var files = new CSharp15ProductProfile().Plan(Product(Fixtures.SagaDesigns(), "orders")).Files.ToDictionary(file => file.Path, file => file.Content);
        CollectionAssert.AreEqual(new[]
        {
            ".gitattributes", ".gitignore", "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props",
            "Orders.CSharp/OrderCoordinator.cs", "Orders.CSharp/Orders.CSharp.csproj", "Orders.CSharp/PaymentPortInput.cs", "Orders.CSharp/PaymentPortOutput.cs",
            "Orders.CSharp/RejectionOutcome.cs", "Orders.CSharp/ReleaseStock.cs", "Orders.CSharp/StockPortOutput.cs",
            "Orders.Requirements/Acceptance.g.cs", "Orders.Requirements/Orders.Requirements.csproj", "Orders.Tests/AC_RETRY_001.cs", "Orders.Tests/AC_RETRY_002.cs",
            "Orders.Tests/Orders.Tests.csproj",
            "Orders.slnx", "global.json", "nuget.config", "rac.toolchain.json", "toolchains/csharp-net11.0.Containerfile"
        }, files.Keys.Order(StringComparer.Ordinal).ToArray());

        // The package of the shared contracts is a dependency at the version that the model binds, from the local registry only.
        StringAssert.Contains(files["Orders.CSharp/Orders.CSharp.csproj"], """<PackageReference Include="Contracts.CSharp" />""");
        StringAssert.Contains(files["Directory.Packages.props"], """<PackageVersion Include="Contracts.CSharp" Version="0.1.0" />""");
        StringAssert.Contains(files["nuget.config"], """<add key="rac-local" value=".rac/registry" />""");
        StringAssert.Contains(files["nuget.config"], """<package pattern="Contracts.CSharp" />""");
        StringAssert.Contains(files["Orders.Tests/Orders.Tests.csproj"], """<ProjectReference Include="../Orders.CSharp/Orders.CSharp.csproj" />""");

        // The bound operation throws with its ID until someone writes it, and the check fails with the ID of its verification case.
        Assert.AreEqual("""
            using Contracts.CSharp;

            namespace Orders.CSharp;

            public sealed class OrderCoordinator : PaymentPortInput
            {
                public OrderCoordinator(bool paymentRetry, PaymentPortOutput payment, StockPortOutput stock) => throw new NotImplementedException();
                public bool PaymentRetry => throw new NotImplementedException();
                public void Rejected(PaymentRejected message) => throw new NotImplementedException();
                public RejectionOutcome HandlePaymentRejection(PaymentRejected rejection) => throw new NotImplementedException("Not implemented: SAGA:OP-HANDLE");
            }

            """.ReplaceLineEndings("\n"), files["Orders.CSharp/OrderCoordinator.cs"]);
        StringAssert.Contains(files["Orders.Requirements/Acceptance.g.cs"], """public const string Id = "SAGA:AC-RETRY-001";""");
        StringAssert.Contains(files["Orders.Requirements/Acceptance.g.cs"], "SAGA:AC-RETRY-001 — The first rejection is delivered twice with retry enabled");
        StringAssert.Contains(files["Orders.Tests/AC_RETRY_001.cs"], "Assert.Fail(Criterion.Failure)");

        // A package uses no other product: it needs no registry.
        var contracts = new CSharp15ProductProfile().Plan(Product(Fixtures.SagaDesigns(), "contracts")).Files.Select(file => file.Path).ToArray();
        CollectionAssert.DoesNotContain(contracts, "nuget.config");
        CollectionAssert.Contains(contracts, "Contracts.CSharp/RequestPayment.cs");
    }

    // ---- The files ----

    [TestMethod]
    public void NothingIsGeneratedFromADesignThatNobodyAccepted()
    {
        using var copy = new SagaCopy();
        var before = copy.Snapshot();
        var generation = Preview(copy);
        Assert.AreEqual(DesignStatus.Pending, generation.Status);
        StringAssert.Contains(generation.Message, "no accepted baseline");
        Assert.IsNull(generation.Token);
        Assert.IsEmpty(generation.Workspaces);

        // The same once a baseline exists and the system changed after it.
        var accepted = copy.Accept();
        copy.Edit(Fixtures.SagaMessages, text => text.ReplaceOnce("attribute attempt : Integer {\n            doc /* 1 for", "attribute attemptNumber : Integer {\n            doc /* 1 for"));
        generation = Preview(copy);
        Assert.AreEqual(DesignStatus.Pending, generation.Status);
        StringAssert.Contains(generation.Message, "changes that nobody accepted");
        Assert.IsNull(generation.Token);
        Assert.HasCount(accepted.Count, copy.Snapshot());
        Assert.HasCount(4, before.Keys.Where(path => !path.StartsWith("models/payloads/", StringComparison.Ordinal)), "Only the models, and the payloads of the messages.");
    }

    [TestMethod]
    public void APlanIsGeneratedWithThePackagesThatItImports()
    {
        using var copy = new SagaCopy();
        var accepted = copy.Accept();

        // The preview writes nothing.
        var generation = Preview(copy);
        Assert.AreEqual("", string.Join("\n", generation.Diagnostics.Where(diagnostic => diagnostic.Severity == RaC.Interchange.Sysml.DiagnosticSeverity.Error)));
        Assert.AreEqual(DesignStatus.Pending, generation.Status);
        CollectionAssert.AreEqual(new[] { "contracts Contracts Contracts.CSharp", "orders Orders Orders.CSharp" },
            generation.Workspaces.Select(workspace => $"{workspace.Unit} {workspace.Product} {workspace.Directory}").ToArray());
        Assert.IsTrue(generation.Workspaces.SelectMany(workspace => workspace.Changes).All(change => change.Action == FileAction.Create));
        StringAssert.Matches(generation.Token, new(@"\Agenerate:orders@csharp:[0-9a-f]{32}\z"));
        Assert.AreEqual(("orders", "csharp"), DesignGenerator.Selection(generation.Token!));
        Assert.IsTrue(DesignGenerator.IsProposal(generation.Token!));
        Assert.IsFalse(DesignGenerator.IsProposal(copy.Load().Derive().Token!));
        SagaCopy.AssertSame(accepted, copy.Snapshot());

        // The reviewed proposal is written. The designs and their baseline do not move.
        var result = DesignGenerator.Apply(generation.Token!, Preview(copy));
        Assert.AreEqual(DesignStatus.Clean, result.Status, result.Message);
        var written = copy.Snapshot();
        foreach (var (path, bytes) in accepted) Assert.AreEqual(bytes, written[path], path);
        CollectionAssert.Contains(written.Keys, "Contracts.CSharp/Contracts.CSharp/PaymentRejected.cs");
        CollectionAssert.Contains(written.Keys, "Orders.CSharp/Orders.CSharp/OrderCoordinator.cs");
        CollectionAssert.Contains(written.Keys, "Orders.CSharp/Orders.Tests/AC_RETRY_001.cs");
        CollectionAssert.Contains(written.Keys, $"Orders.CSharp/{FileWriter.RecordFile}");
        // Payments is another plan: generating Orders writes nothing of it.
        Assert.IsFalse(written.Keys.Any(path => path.StartsWith("Payments", StringComparison.Ordinal)));
        Assert.HasCount(result.Written.Count + 2 + accepted.Count, written);

        // Running twice changes no file: the second preview is clean, and applying it writes nothing.
        var again = Preview(copy);
        Assert.AreEqual(DesignStatus.Clean, again.Status);
        Assert.IsTrue(again.Workspaces.SelectMany(workspace => workspace.Changes).All(change => change.Action == FileAction.Preserve));
        var second = DesignGenerator.Apply(again.Token!, Preview(copy));
        Assert.AreEqual(DesignStatus.Clean, second.Status);
        Assert.IsEmpty(second.Written);
        SagaCopy.AssertSame(written, copy.Snapshot());
    }

    [TestMethod]
    public void TheWorkOfSomeoneIsNeverReplaced()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(Preview(copy).Token!, Preview(copy)).Status);

        // The body of an operation is the user's: the file was created once, and stays as it is.
        const string coordinator = "Orders.CSharp/Orders.CSharp/OrderCoordinator.cs";
        copy.Edit(coordinator, text => text.ReplaceOnce("""throw new NotImplementedException("Not implemented: SAGA:OP-HANDLE")""", "RejectionOutcome.Ignored"));
        var edited = copy.Snapshot();
        var generation = Preview(copy);
        Assert.AreEqual(DesignStatus.Clean, generation.Status);
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(generation.Token!, Preview(copy)).Status);
        SagaCopy.AssertSame(edited, copy.Snapshot());

        // A file that RaC generates and that someone changed is a conflict: nothing is written anywhere.
        copy.Edit("Orders.CSharp/Orders.Requirements/Acceptance.g.cs", text => text + "// A note.\n");
        // The product of the package would be written again, were it not for the conflict.
        File.Delete(Path.Combine(copy.Root, "Contracts.CSharp", "Contracts.CSharp", "RequestPayment.cs"));
        var before = copy.Snapshot();
        generation = Preview(copy);
        Assert.AreEqual(DesignStatus.Conflict, generation.Status);
        var conflict = generation.Workspaces.Single(workspace => workspace.Unit == "orders").Changes.Single(change => change.Action == FileAction.Conflict);
        Assert.AreEqual("Orders.Requirements/Acceptance.g.cs", conflict.Path);
        var result = DesignGenerator.Apply(generation.Token!, Preview(copy));
        Assert.AreEqual(DesignStatus.Conflict, result.Status);
        Assert.IsEmpty(result.Written);
        SagaCopy.AssertSame(before, copy.Snapshot());
    }

    [TestMethod]
    public void AStaleProposalWritesNothing()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        var reviewed = Preview(copy).Token!;

        // The manifest changes after the review, and the change is accepted: the proposal no longer names what would be written.
        copy.Edit(Fixtures.SagaPlans, text => text.ReplaceOnce("    targets: [csharp, rust, typescript]\n", "    targets: [csharp]\n"));
        var workspace = copy.Load();
        Assert.AreEqual(DesignStatus.Clean, workspace.Apply(workspace.Derive().Token).Status);
        var before = copy.Snapshot();
        var result = DesignGenerator.Apply(reviewed, Preview(copy));
        Assert.AreEqual(DesignStatus.Conflict, result.Status);
        StringAssert.Contains(result.Message, reviewed);
        SagaCopy.AssertSame(before, copy.Snapshot());

        // A token of rac design derive is not one of a generation.
        Assert.IsNull(DesignGenerator.Selection(copy.Load().Derive().Token!));
        Assert.IsNull(DesignGenerator.Selection("generate:orders:0123"));
    }

    [TestMethod]
    public void OnlyAPlanAndATargetThatItSelectsAreGenerated()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        var before = copy.Snapshot();

        var unknown = Preview(copy, "Billing");
        Assert.AreEqual(DesignStatus.Invalid, unknown.Status);
        CollectionAssert.AreEqual(new[] { "unknown-plan" }, unknown.Diagnostics.Errors());
        StringAssert.Contains(unknown.Message, "Orders, Payments");

        // Payments selects PHP and PowerShell: its C# is nobody's decision.
        var other = Preview(copy, "payments");
        Assert.AreEqual(DesignStatus.Invalid, other.Status);
        CollectionAssert.AreEqual(new[] { "target-not-selected" }, other.Diagnostics.Errors());
        StringAssert.Contains(other.Message, "php, powershell");
        Assert.IsNull(other.Token);

        // A plan is named by its ID or by its name, and the folder of the workspaces is the caller's choice.
        var output = Path.Combine(copy.Root, "out");
        var byId = Preview(copy, "orders", output: output);
        Assert.AreEqual(DesignStatus.Pending, byId.Status);
        Assert.AreEqual(Preview(copy, "Orders", output: output).Token, byId.Token);
        SagaCopy.AssertSame(before, copy.Snapshot());
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(byId.Token!, Preview(copy, "orders", output: output)).Status);
        Assert.IsTrue(File.Exists(Path.Combine(output, "Orders.CSharp", "Orders.slnx")));
        Assert.IsFalse(Directory.Exists(Path.Combine(copy.Root, "Orders.CSharp")));
    }

    // ---- Helpers ----

    /// <summary>Compiles the projection of a product like a project of its workspace: nullable, implicit usings, and warnings as errors.</summary>
    private static byte[] Compile(ProductModel product, MetadataReference[] references)
    {
        const string usings = "global using System; global using System.Collections.Generic; global using System.IO; global using System.Linq; " +
            "global using System.Net.Http; global using System.Threading; global using System.Threading.Tasks;";
        var framework = Directory.EnumerateFiles(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "System*.dll")
            .Where(file => !file.Contains(".Native.", StringComparison.Ordinal)).Select(file => MetadataReference.CreateFromFile(file));
        var sources = new CSharpTransformer().Project(product).Select(file => file.Content).Append(usings);
        var compilation = CSharpCompilation.Create(product.Name + CSharpTransformer.Suffix, sources.Select(source => CSharpSyntaxTree.ParseText(source)), [.. framework, .. references],
            new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable, generalDiagnosticOption: ReportDiagnostic.Error));
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        Assert.IsTrue(result.Success, $"{product.Name}:\n{string.Join('\n', result.Diagnostics)}");
        return image.ToArray();
    }

    /// <summary>
    /// Reads the last of the images, after those of the products that it uses, with the reader of the C# transformer. The
    /// model gives only the IDs of the bound operations, which no assembly holds.
    /// </summary>
    private static ProductModel ReadBack(ProductModel model, byte[][] images)
    {
        var context = new AssemblyLoadContext(model.Name, isCollectible: true);
        try
        {
            var assemblies = images.Select(image => context.LoadFromStream(new MemoryStream(image))).ToArray();
            var operations = new Dictionary<MethodInfo, string>();
            foreach (var type in model.Types)
            {
                var projected = assemblies[^1].GetType($"{model.Name}{CSharpTransformer.Suffix}.{type.Name}", throwOnError: true)!;
                foreach (var method in type.Methods.Where(method => method.Operation != null))
                    operations[projected.GetMethods(Declared).Single(candidate => candidate.Name == method.Name)] = method.Operation!;
            }
            return CSharpTransformer.Read(assemblies[^1].GetExportedTypes()[0], operations);
        }
        finally { context.Unload(); }
    }
}
