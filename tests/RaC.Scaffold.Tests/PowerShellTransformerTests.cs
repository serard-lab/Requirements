using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Scaffold.Model;
using RaC.Templates.PowerShell;

namespace RaC.Scaffold.Tests;

/// <summary>
/// Which types of a product the PowerShell transformer writes in C#, and how it writes the others. The golden files of
/// result, builder, shapes and library hold its ordinary output, which scripts/Test-GoldenWorkspace.ps1 imports, analyzes
/// and tests in both images.
/// </summary>
[TestClass]
public sealed class PowerShellTransformerTests
{
    private static readonly TypeRef Text = new BasicRef(BasicType.Text);
    private static readonly TypeRef Int = new BasicRef(BasicType.Int32);

    /// <summary>One row per row of PLAN-PowerShell-Examples.md §3: a type and whether it is C#.</summary>
    public static IEnumerable<object[]> Rows =>
    [
        ["an enumeration", new ProductType("Color", TypeShape.Enum) { Cases = ["Red"] }, false],
        ["an interface", new ProductType("IShape", TypeShape.Interface), true],
        ["a record", new ProductType("Point", TypeShape.Record) { Fields = [new("X", Int)] }, true],
        ["a generic class", new ProductType("Box", TypeShape.Class) { TypeParameters = ["T"] }, true],
        ["a class with a generic method", Class(new ProductMethod("Map", [], Text) { TypeParameters = ["U"] }), true],
        ["an abstract class", new ProductType("Base", TypeShape.Class) { IsAbstract = true, IsOpen = true }, true],
        ["a class with a protected method", Class(new ProductMethod("Check", [], null) { Visibility = Visibility.Protected }), true],
        ["a class with a virtual method", Class(new ProductMethod("Check", [], null) { Inheritance = Inheritance.Virtual }), true],
        ["a class with a property", new ProductType("Thing", TypeShape.Class) { Properties = [new("Name", Text, PropertyAccess.Read)] }, true],
        ["a class with an out parameter", Class(new ProductMethod("TryFind", [new("found", Int) { Direction = ParameterDirection.Out }], new BasicRef(BasicType.Bool))), true],
        ["a class with a default value", Class(new ProductMethod("Find", [new("name", Text) { HasDefault = true }], null)), true],
        ["a module", new ProductType("Tools", TypeShape.Module) { Methods = [new("Run", [], null) { IsStatic = true }] }, true],
        ["an annotation", new ProductType("StoredAttribute", TypeShape.Annotation), true],
        ["a concrete class", Class(new ProductMethod("Run", [new("each", new CallbackRef([Int], Text))], new AsyncRef(Text)) { IsStatic = true }), false],
        ["an exception", new ProductType("Failure", TypeShape.Class) { Base = new ErrorRef(), IsOpen = true, Constructors = [[new("message", Text)]] }, false]
    ];

    [TestMethod]
    [DynamicData(nameof(Rows))]
    public void ATypeIsCSharpWhenPowerShellCannotDeclareIt(string shape, ProductType type, bool csharp) =>
        Assert.AreEqual(csharp, PowerShellTransformer.CSharpTypes(new("Shapes", [type])).Contains(type.Name), shape);

    [TestMethod]
    public void AnEnumerationThatACSharpTypeUsesIsCSharp()
    {
        var used = PowerShellTransformer.CSharpTypes(new("Shapes",
        [
            new("Color", TypeShape.Enum) { Cases = ["Red"] },
            new("Label", TypeShape.Record) { Fields = [new("Color", Shape("Color"))] },
            new("Mood", TypeShape.Enum) { Cases = ["Calm"] },
            Class(new ProductMethod("Feel", [new("mood", Shape("Mood"))], null))
        ]));
        CollectionAssert.AreEquivalent(new[] { "Color", "Label" }, used.ToArray(), "Mood is used by a PowerShell class only.");
    }

    [TestMethod]
    public void AClassOfPowerShellUsesTheCSharpTypesByTheirNamespace()
    {
        var files = Sources(
            new("IEvent", TypeShape.Interface),
            new("Placed", TypeShape.Record) { Implements = [Shape("IEvent")], Fields = [new("Id", Text)] },
            new("Mood", TypeShape.Enum) { Cases = ["Calm", "Busy"] },
            new("Saga", TypeShape.Class)
            {
                Constructors = [[new("id", Text)], [new("id", Text), new("retry", new BasicRef(BasicType.Bool))]],
                Methods =
                [
                    new("Handle", [new("message", Shape("IEvent"))], new OptionalRef(Shape("IEvent"))) { Operation = "SHAPES:OP-HANDLE" },
                    new("Count", [new("input", new OptionalRef(Int)), new("mood", new OptionalRef(Shape("Mood")))], new ListRef(Text)) { IsStatic = true },
                    new("Later", [new("each", new CallbackRef([Shape("Placed")], null)), new("token", new CancellationRef())], new AsyncRef(null))
                ]
            });
        Assert.AreEqual("""
            # The PowerShell types of Shapes. Its other types are C#, in Types/, which Shapes.Types.psm1 loads first.
            using namespace Shapes.PowerShell
            using namespace System.Collections.Generic
            using namespace System.Threading
            using namespace System.Threading.Tasks

            enum Mood {
                Calm
                Busy
            }

            class Saga {
                Saga([string] $id) {
                    throw [System.NotImplementedException]::new()
                }

                Saga([string] $id, [bool] $retry) {
                    throw [System.NotImplementedException]::new()
                }

                [IEvent] Handle([IEvent] $message) {
                    throw [System.NotImplementedException]::new('Not implemented: SHAPES:OP-HANDLE')
                }

                static [IReadOnlyList[string]] Count([Nullable[int]] $inputValue, [Nullable[Mood]] $mood) {
                    throw [System.NotImplementedException]::new()
                }

                [Task] Later([Action[Placed]] $each, [CancellationToken] $token) {
                    throw [System.NotImplementedException]::new()
                }
            }

            """.ReplaceLineEndings("\n"), files["Shapes.psm1"]);
        CollectionAssert.AreEquivalent(new[] { "Types/IEvent.cs", "Types/Placed.cs", "Shapes.psm1" }, files.Keys.ToArray());
        StringAssert.StartsWith(files["Types/Placed.cs"], "namespace Shapes.PowerShell;\n");
    }

    [TestMethod]
    public void ATypeOfAnotherProductIsNamedInFull()
    {
        var files = Sources(
            Class(new ProductMethod("Build", [], new DeclaredRef("Result", "TypedResult", [Int, Text]) { CSharpName = "Result" })),
            new("Holder", TypeShape.Record) { Fields = [new("Inner", new DeclaredRef("Result", "TypedResult", [Int, Text]) { CSharpName = "Result" })] });
        StringAssert.Contains(files["Shapes.psm1"], "[Result.PowerShell.Result[int, string]] Build() {");
        StringAssert.StartsWith(files["Types/Holder.cs"], "using Result.PowerShell;\n\nnamespace Shapes.PowerShell;\n");
    }

    [TestMethod]
    public void AnExtensionIsAMethodOfItsTypeAndAPendingValueAwaits()
    {
        var parcel = new DeclaredRef("Shapes", "Parcel", [new ParameterRef("T")]);
        var files = Sources(
            new("Parcel", TypeShape.Record) { TypeParameters = ["T"], Fields = [new("Content", new ParameterRef("T"))] },
            new("Shelves", TypeShape.Module)
            {
                Methods = [new("OpenAsync", [new("pending", new AsyncRef(parcel))], new AsyncRef(new ParameterRef("T"))) { IsStatic = true, IsExtension = true, TypeParameters = ["T"] }]
            });
        CollectionAssert.AreEquivalent(new[] { "Types/Parcel.cs", "Types/PendingParcel.cs", "Shapes.psm1" }, files.Keys.ToArray());
        StringAssert.Contains(files["Types/PendingParcel.cs"], "public Task<T> OpenAsync() => throw new NotImplementedException();");
        StringAssert.Contains(files["Types/PendingParcel.cs"], "public Parcel<T> Await(CancellationToken token = default) => throw new NotImplementedException();");
        StringAssert.StartsWith(files["Shapes.psm1"], "# Every type of Shapes is C#");
    }

    [TestMethod]
    public void APendingValueNamesItsTypeInCSharp()
    {
        // As Result's TypedResult, which C# names Result<TResult, TError>.
        var parcel = new DeclaredRef("Shapes", "TypedParcel", [new ParameterRef("T")]) { CSharpName = "Parcel" };
        var files = Sources(
            new("TypedParcel", TypeShape.Record) { CSharpName = "Parcel", TypeParameters = ["T"], Fields = [new("Content", new ParameterRef("T"))] },
            new("Shelves", TypeShape.Module)
            {
                Methods = [new("OpenAsync", [new("pending", new AsyncRef(parcel))], new AsyncRef(new ParameterRef("T"))) { IsStatic = true, IsExtension = true, TypeParameters = ["T"] }]
            });
        StringAssert.Contains(files["Types/PendingTypedParcel.cs"], "public PendingTypedParcel(Task<Parcel<T>> @value)");
        StringAssert.Contains(files["Types/PendingTypedParcel.cs"], "public Parcel<T> Await(CancellationToken token = default)");
    }

    [TestMethod]
    [DataRow("Result")]
    [DataRow("Shop.Orders")]
    public void AComponentNamesItsModule(string component)
    {
        Assert.AreEqual(component, PowerShellTransformer.Module(component));
        Assert.AreEqual(component + ".PowerShell", PowerShellTransformer.Namespace(component));
    }

    [TestMethod]
    [DataRow("Shop-Orders")]
    [DataRow("Shop..Orders")]
    [DataRow("1Shop")]
    public void AModuleHasAPlainName(string component) =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => PowerShellTransformer.Module(component)).Message, "cannot be named");

    [TestMethod]
    public void TheNameGivesTheGuidOfTheModule()
    {
        var guid = PowerShellTransformer.ModuleGuid("Result");
        Assert.AreEqual(guid, PowerShellTransformer.ModuleGuid("Result"));
        Assert.AreNotEqual(guid, PowerShellTransformer.ModuleGuid("Builder"));
        Assert.AreEqual('8', guid.ToString()[14], "A UUID of version 8.");
    }

    [TestMethod]
    public void AClassCannotExtendATypeThatIsNotAProductsOrAnError() =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() =>
            Sources(new ProductType("Odd", TypeShape.Class) { Base = new AnyRef() })).Message, "Odd extends any");

    private static ProductType Class(ProductMethod method) => new("Thing", TypeShape.Class) { Constructors = [[]], Methods = [method] };

    private static DeclaredRef Shape(string name) => new("Shapes", name, []);

    private static Dictionary<string, string> Sources(params ProductType[] types) =>
        new PowerShellTransformer().Project(new("Shapes", types)).ToDictionary(file => file.Path, file => file.Content);
}
