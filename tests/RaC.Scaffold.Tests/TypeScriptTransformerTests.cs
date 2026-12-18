using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Scaffold.Model;
using RaC.Scaffold.Verification;
using RaC.Templates.TypeScript;

namespace RaC.Scaffold.Tests;

/// <summary>
/// What the TypeScript transformer does with names that clash, and what it refuses. The golden files of result, builder
/// and shapes hold its ordinary output, which scripts/Test-GoldenWorkspace.ps1 compiles and checks with Prettier.
/// </summary>
[TestClass]
public sealed class TypeScriptTransformerTests
{
    private static readonly TypeRef Text = new BasicRef(BasicType.Text);

    [TestMethod]
    [DataRow("Builder", "builder")]
    [DataRow("OrderSaga", "order-saga")]
    [DataRow("Shop.HTTPServer", "shop-http-server")]
    [DataRow("My_Type", "my-type")]
    public void AComponentNamesItsPackage(string component, string package) => Assert.AreEqual(package, TypeScriptTransformer.Package(component));

    [TestMethod]
    [DataRow("_Hidden")]
    [DataRow("Café")]
    public void APackageNameIsWhatNpmAccepts(string component) =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => TypeScriptTransformer.Package(component)).Message, "An npm package cannot be named");

    [TestMethod]
    [DataRow("IsOk", "isOk")]
    [DataRow("HTTPServer", "httpServer")]
    [DataRow("IO", "io")]
    [DataRow("IEvent", "iEvent")]
    [DataRow("value", "value")]
    public void AMemberIsInCamelCase(string name, string camel) => Assert.AreEqual(camel, TypeScriptTransformer.Camel(name));

    [TestMethod]
    public void ATypeOfAnotherProductGetsAnotherNameWhenItsNameIsTaken()
    {
        var sources = Sources(new ProductType("Result", TypeShape.Record) { Fields = [new("Inner", new DeclaredRef("Other", "Result", [Text]))] });
        Assert.AreEqual("""
            import type { Result as OtherResult } from "@rac-local/other";

            export class Result {
              readonly inner: OtherResult<string>;

              constructor(inner: OtherResult<string>) {
                this.inner = inner;
              }
            }

            """.ReplaceLineEndings("\n"), sources["src/result.ts"]);
    }

    [TestMethod]
    public void AProductCanNameATypeError()
    {
        var sources = Sources(new ProductType("Error", TypeShape.Class) { Methods = [new("Explain", [], Text)] });
        StringAssert.Contains(sources["src/error.ts"], "  explain(): string {\n    throw new globalThis.Error(\"Not yet implemented\");\n  }");
    }

    [TestMethod]
    public void AModuleIsNotTheIndex()
    {
        var sources = Sources(new ProductType("Index", TypeShape.Enum) { Cases = ["A"] });
        CollectionAssert.AreEqual(new[] { "src/index.ts", "src/index-type.ts" }, sources.Keys.ToArray());
        StringAssert.Contains(sources["src/index.ts"], "export { Index } from \"./index-type.ts\";\n");
    }

    [TestMethod]
    public void AMemberDoesNotReplaceOneThatEveryClassHas()
    {
        var sources = Sources(new ProductType("Thing", TypeShape.Class)
        {
            Methods = [new("Constructor", [], null), new("Name", [], Text) { IsStatic = true }]
        });
        StringAssert.Contains(sources["src/thing.ts"], "  constructor_(): void {");
        StringAssert.Contains(sources["src/thing.ts"], "  static name_(): string {");
    }

    [TestMethod]
    public void AClassHasWhatItsInterfaceAsks()
    {
        // C# implements Size explicitly, so the class does not show it.
        var sources = Sources(
            new ProductType("ISized", TypeShape.Interface) { Properties = [new("Size", new BasicRef(BasicType.Int64), PropertyAccess.Read)] },
            new ProductType("Box", TypeShape.Class) { Implements = [new DeclaredRef("Shapes", "ISized", [])], Constructors = [[]] });
        StringAssert.Contains(sources["src/box.ts"], "export class Box implements ISized {\n  // The state goes here.\n\n  get size(): bigint {\n");
    }

    [TestMethod]
    public void ATypeParameterThatNothingUsesIsMarked()
    {
        // TypeScript refuses it otherwise, and nobody names the type parameters of a type that they use.
        var sources = Sources(new ProductType("Tag", TypeShape.Record) { TypeParameters = ["T"], Fields = [new("Name", Text)] },
            new ProductType("ITag", TypeShape.Interface) { TypeParameters = ["T"] });
        StringAssert.Contains(sources["src/tag.ts"], "export class Tag<_T> {");
        StringAssert.Contains(sources["src/i-tag.ts"], "export interface ITag<_T> {}");
    }

    [TestMethod]
    public void WhatTypeScriptCannotExpressIsNamed()
    {
        Refuses("IFind.Find is static, which an interface cannot declare", new ProductType("IFind", TypeShape.Interface) { Methods = [new("Find", [], null) { IsStatic = true }] });
        Refuses("Thing has two members named size", new ProductType("Thing", TypeShape.Class)
        {
            Properties = [new("Size", new BasicRef(BasicType.Int32), PropertyAccess.Read)], Methods = [new("size", [], null)]
        });
        Refuses("Thing implements IThing, an interface of Other", new ProductType("Thing", TypeShape.Class) { Implements = [new DeclaredRef("Other", "IThing", [])] });
        Refuses("a type parameter is named Item, as a type of the product is",
            new ProductType("Item", TypeShape.Record), new ProductType("Box", TypeShape.Record) { TypeParameters = ["Item"], Fields = [new("Content", new ParameterRef("Item"))] });
        Refuses("Shapes has two types in module my-type", new ProductType("MyType", TypeShape.Class), new ProductType("My_Type", TypeShape.Class));
    }

    [TestMethod]
    public void ADependencyNeedsItsVersion()
    {
        var model = StandardFixtures.Builder with { Product = StandardFixtures.Builder.Product! with { DependencyVersions = new Dictionary<string, string>() } };
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Fixtures.BuiltIn.Plan("typescript", model)).Message, "Builder uses Result, whose version is unknown");
    }

    [TestMethod]
    public void TheProductHasAPackageOfItsOwn()
    {
        var model = StandardFixtures.Result with { Product = StandardFixtures.Result.Product! with { Name = "ResultTests", Types = [] } };
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Fixtures.BuiltIn.Plan("typescript", model)).Message,
            "The package of ResultTests would be the one of the requirements or of the tests.");
    }

    /// <summary>A workspace without a product has only the tests, as with the packs that write no product.</summary>
    [TestMethod]
    public void AProductIsOptional()
    {
        var plan = Fixtures.BuiltIn.Plan("typescript", StandardFixtures.Builder with { Product = null });
        Assert.IsFalse(plan.Files.Any(file => file.Path.StartsWith("packages/builder/", StringComparison.Ordinal) || file.Path == ".npmrc"));
        Assert.DoesNotContain("publish\"", plan.Content("rac.toolchain.json"));
        Assert.DoesNotContain("\"dependencies\"", plan.Content("package.json"));
        Assert.DoesNotContain("@rac-local/builder\"", plan.Content("packages/builder-tests/package.json"));
    }

    private static Dictionary<string, string> Sources(params ProductType[] types) =>
        new TypeScriptTransformer().Project(new("Shapes", types)).ToDictionary(file => file.Path, file => file.Content);

    private static void Refuses(string reason, params ProductType[] types) =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Sources(types)).Message, reason);
}
