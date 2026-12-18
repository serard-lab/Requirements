using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Scaffold.Model;
using RaC.Scaffold.Verification;
using RaC.Templates.Rust;

namespace RaC.Scaffold.Tests;

/// <summary>
/// What the Rust transformer does with names that clash, and what it refuses. The golden files of result, builder and
/// shapes hold its ordinary output, which scripts/Test-GoldenWorkspace.ps1 compiles and lints.
/// </summary>
[TestClass]
public sealed class RustTransformerTests
{
    private static readonly TypeRef Text = new BasicRef(BasicType.Text);

    [TestMethod]
    [DataRow("Builder", "builder")]
    [DataRow("OrderSaga", "order_saga")]
    [DataRow("Shop.HTTPServer", "shop_http_server")]
    public void AComponentNamesItsCrate(string component, string crate) => Assert.AreEqual(crate, RustTransformer.Crate(component));

    [TestMethod]
    [DataRow("Core")]
    [DataRow("Test")]
    [DataRow("Type")]
    public void ACrateCannotHideAnother(string component) =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => RustTransformer.Crate(component)).Message, "A Rust crate cannot be named");

    [TestMethod]
    public void AProductCanUseANameOfTheStandardLibrary()
    {
        var sources = Sources(new ProductType("Option", TypeShape.Record) { Fields = [new("Name", new OptionalRef(Text)), new("Parts", new ListRef(Text))] });
        StringAssert.Contains(sources["src/option.rs"], "pub struct Option {\n    pub name: std::option::Option<String>,\n    pub parts: Vec<String>,\n}");
    }

    [TestMethod]
    public void ATypeOfAnotherProductKeepsItsPathWhenItsNameIsTaken()
    {
        var sources = Sources(new ProductType("Result", TypeShape.Record) { Fields = [new("Inner", new DeclaredRef("Other", "Result", [Text]))] });
        Assert.AreEqual("#[derive(Debug, Clone, PartialEq)]\npub struct Result {\n    pub inner: other::Result<String>,\n}\n", sources["src/result.rs"]);
    }

    [TestMethod]
    public void AModuleIsNotTheRootOfItsCrate()
    {
        var sources = Sources(new ProductType("Lib", TypeShape.Enum) { Cases = ["A"] }, new ProductType("Type", TypeShape.Enum) { Cases = ["B"] });
        CollectionAssert.AreEqual(new[] { "src/lib.rs", "src/lib_type.rs", "src/type.rs" }, sources.Keys.ToArray());
        StringAssert.Contains(sources["src/lib.rs"], "mod lib_type;\nmod r#type;\n\npub use lib_type::Lib;\npub use r#type::Type;\n");
    }

    [TestMethod]
    public void AValueThatHoldsACallbackDerivesNothing()
    {
        var sources = Sources(new ProductType("Hook", TypeShape.Record) { Fields = [new("Run", new CallbackRef([Text], null))] });
        Assert.AreEqual("pub struct Hook {\n    pub run: Box<dyn FnMut(String)>,\n}\n", sources["src/hook.rs"]);
    }

    [TestMethod]
    public void WhatRustCannotExpressIsNamed()
    {
        ProductMethod generic = new("Find", [], null) { TypeParameters = ["U"] };
        Refuses("IFind.Find is static or generic", new ProductType("IFind", TypeShape.Interface) { Methods = [generic] });
        Refuses("no field of Tag uses its type parameter T", new ProductType("Tag", TypeShape.Record) { TypeParameters = ["T"], Fields = [new("Name", Text)] });
        Refuses("Thing has two functions named set_size", new ProductType("Thing", TypeShape.Class)
        {
            Properties = [new("Size", new BasicRef(BasicType.Int32), PropertyAccess.Write)], Methods = [new("SetSize", [], null)]
        });
        Refuses("Thing implements IThing, an interface of Other", new ProductType("Thing", TypeShape.Class) { Implements = [new DeclaredRef("Other", "IThing", [])] });
        Refuses("Shapes has two types in module my_type", new ProductType("MyType", TypeShape.Class), new ProductType("My_Type", TypeShape.Class));
    }

    [TestMethod]
    public void ADependencyNeedsItsVersion()
    {
        var model = StandardFixtures.Builder with { Product = StandardFixtures.Builder.Product! with { DependencyVersions = new Dictionary<string, string>() } };
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Fixtures.BuiltIn.Plan("rust", model)).Message, "Builder uses Result, whose version is unknown");
    }

    /// <summary>A workspace without a product has only the tests, as with the packs that write no product.</summary>
    [TestMethod]
    public void AProductIsOptional()
    {
        var plan = Fixtures.BuiltIn.Plan("rust", StandardFixtures.Builder with { Product = null });
        Assert.IsFalse(plan.Files.Any(file => file.Path.StartsWith("crates/builder/", StringComparison.Ordinal) || file.Path == ".cargo/config.toml"));
        Assert.DoesNotContain("publish\"", plan.Content("rac.toolchain.json"));
    }

    private static Dictionary<string, string> Sources(params ProductType[] types) =>
        new RustTransformer().Project(new("Shapes", types)).ToDictionary(file => file.Path, file => file.Content);

    private static void Refuses(string reason, params ProductType[] types) =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Sources(types)).Message, reason);
}
