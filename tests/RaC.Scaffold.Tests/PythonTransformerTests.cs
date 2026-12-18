using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Scaffold.Model;
using RaC.Scaffold.Verification;
using RaC.Templates.Python;

namespace RaC.Scaffold.Tests;

/// <summary>
/// What the Python transformer does with names that clash, and what it refuses. The golden files of result, builder and
/// shapes hold its ordinary output, which scripts/Test-GoldenWorkspace.ps1 checks with Ruff and mypy.
/// </summary>
[TestClass]
public sealed class PythonTransformerTests
{
    private static readonly TypeRef Text = new BasicRef(BasicType.Text);

    [TestMethod]
    [DataRow("Builder", "builder")]
    [DataRow("OrderSaga", "order-saga")]
    [DataRow("Shop.HTTPServer", "shop-http-server")]
    [DataRow("My_Type", "my-type")]
    public void AComponentNamesItsDistribution(string component, string distribution) =>
        Assert.AreEqual(distribution, PythonTransformer.Distribution(component));

    [TestMethod]
    [DataRow("_Hidden")]
    [DataRow("Café")]
    public void ADistributionNameIsWhatUvAccepts(string component) =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => PythonTransformer.Distribution(component)).Message, "A Python distribution cannot be named");

    [TestMethod]
    [DataRow("Json")]
    [DataRow("Conftest")]
    public void APackageIsNotHiddenByTheStandardLibraryOrTheTests(string component) =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => PythonTransformer.Distribution(component)).Message, "the module of the standard library or of the tests would hide it");

    [TestMethod]
    [DataRow("IsOk", "is_ok")]
    [DataRow("HTTPServer", "http_server")]
    [DataRow("IO", "io")]
    [DataRow("IEvent", "i_event")]
    [DataRow("value", "value")]
    public void AMemberIsInSnakeCase(string name, string snake) => Assert.AreEqual(snake, PythonTransformer.Snake(name));

    [TestMethod]
    public void ATypeOfAnotherProductIsNamedByItsModuleWhenItsNameIsTaken()
    {
        var sources = Sources(new ProductType("Result", TypeShape.Record) { Fields = [new("Inner", new DeclaredRef("Other", "Result", [Text]))] });
        Assert.AreEqual("""
            from dataclasses import dataclass

            import other


            @dataclass(frozen=True, slots=True)
            class Result:
                inner: other.Result[str]

            """.ReplaceLineEndings("\n"), sources["result.py"]);
    }

    [TestMethod]
    public void AProductCanNameATypeAsTheStandardLibraryDoes()
    {
        var sources = Sources(new ProductType("Sequence", TypeShape.Class) { Methods = [new("Items", [], new ListRef(Text))] });
        Assert.AreEqual("""
            import collections.abc


            class Sequence:
                # The state goes here.

                def items(self) -> collections.abc.Sequence[str]:
                    raise NotImplementedError

            """.ReplaceLineEndings("\n"), sources["sequence.py"]);
    }

    [TestMethod]
    public void AModuleIsNotAKeyword()
    {
        var sources = Sources(new ProductType("Match", TypeShape.Enum) { Cases = ["Exact"] });
        CollectionAssert.AreEqual(new[] { "__init__.py", "py.typed", "match_.py" }, sources.Keys.ToArray());
        StringAssert.Contains(sources["__init__.py"], "from .match_ import Match\n");
    }

    [TestMethod]
    public void AClassHasWhatItsProtocolAsks()
    {
        // C# implements Size explicitly, so the class does not show it.
        var sources = Sources(
            new ProductType("ISized", TypeShape.Interface) { Properties = [new("Size", new BasicRef(BasicType.Int64), PropertyAccess.Read)] },
            new ProductType("Box", TypeShape.Class) { Implements = [new DeclaredRef("Shapes", "ISized", [])], Constructors = [[]] });
        StringAssert.Contains(sources["box.py"], "class Box(ISized):\n    # The state goes here.\n\n    @property\n    def size(self) -> int:\n");
    }

    [TestMethod]
    public void ModulesThatImportEachOtherImportLazily()
    {
        // Tree and Node return each other, so each would find the other half-made. Leaf only imports Node. Ruff sorts
        // the lazy imports after the others.
        var sources = Sources(
            new ProductType("Tree", TypeShape.Class)
            {
                Methods = [new("Root", [], new DeclaredRef("Shapes", "Node", [])), new("Size", [], new DeclaredRef("Shapes", "Unit", []))]
            },
            new ProductType("Node", TypeShape.Class) { Methods = [new("Owner", [], new DeclaredRef("Shapes", "Tree", []))] },
            new ProductType("Leaf", TypeShape.Class) { Methods = [new("Parent", [], new DeclaredRef("Shapes", "Node", []))] },
            new ProductType("Unit", TypeShape.Enum) { Cases = ["Meter"] });
        StringAssert.StartsWith(sources["tree.py"], "from .unit import Unit\nlazy from .node import Node\n");
        StringAssert.StartsWith(sources["node.py"], "lazy from .tree import Tree\n");
        StringAssert.StartsWith(sources["leaf.py"], "from .node import Node\n");
    }

    [TestMethod]
    public void WhatPythonCannotExpressIsNamed()
    {
        Refuses("Thing has two members named size", new ProductType("Thing", TypeShape.Class)
        {
            Properties = [new("Size", new BasicRef(BasicType.Int32), PropertyAccess.Read)], Methods = [new("size", [], null)]
        });
        Refuses("Thing implements IThing, an interface of Other", new ProductType("Thing", TypeShape.Class) { Implements = [new DeclaredRef("Other", "IThing", [])] });
        Refuses("a type parameter is named Item, as a type of the product is",
            new ProductType("Item", TypeShape.Record), new ProductType("Box", TypeShape.Record) { TypeParameters = ["Item"], Fields = [new("Content", new ParameterRef("Item"))] });
        Refuses("Shapes has two types in module my_type", new ProductType("MyType", TypeShape.Class), new ProductType("My_Type", TypeShape.Class));
        Refuses("Color has two cases named DARK_RED", new ProductType("Color", TypeShape.Enum) { Cases = ["DarkRed", "Dark_Red"] });
    }

    [TestMethod]
    public void ADependencyNeedsItsVersion()
    {
        var model = StandardFixtures.Builder with { Product = StandardFixtures.Builder.Product! with { DependencyVersions = new Dictionary<string, string>() } };
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Fixtures.BuiltIn.Plan("python", model)).Message, "Builder uses Result, whose version is unknown");
    }

    [TestMethod]
    public void TheProductHasADistributionOfItsOwn()
    {
        var model = StandardFixtures.Result with { Product = StandardFixtures.Result.Product! with { Name = "ResultRequirements", Types = [] } };
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Fixtures.BuiltIn.Plan("python", model)).Message,
            "The distribution of ResultRequirements would be the one of the requirements.");
    }

    /// <summary>A workspace without a product has only the tests, as with the packs that write no product.</summary>
    [TestMethod]
    public void AProductIsOptional()
    {
        var plan = Fixtures.BuiltIn.Plan("python", StandardFixtures.Builder with { Product = null });
        Assert.IsFalse(plan.Files.Any(file => file.Path.StartsWith("packages/builder/", StringComparison.Ordinal)));
        Assert.DoesNotContain("publish\"", plan.Content("rac.toolchain.json"));
        Assert.DoesNotContain("tool.uv.index", plan.Content("pyproject.toml"));
        Assert.DoesNotContain("\"builder\"", plan.Content("pyproject.toml"));
    }

    private static Dictionary<string, string> Sources(params ProductType[] types) =>
        new PythonTransformer().Project(new("Shapes", types)).ToDictionary(file => file.Path, file => file.Content);

    private static void Refuses(string reason, params ProductType[] types) =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Sources(types)).Message, reason);
}
