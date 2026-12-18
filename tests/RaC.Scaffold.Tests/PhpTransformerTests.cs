using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Scaffold.Model;
using RaC.Templates.PHP;

namespace RaC.Scaffold.Tests;

/// <summary>
/// What the PHP transformer does with names, with templates that PHPStan would refuse, and what it refuses. The golden
/// files of result, builder, shapes and library hold its ordinary output, which scripts/Test-GoldenWorkspace.ps1 checks
/// with PHPStan and PHP-CS-Fixer.
/// </summary>
[TestClass]
public sealed class PhpTransformerTests
{
    private static readonly TypeRef Text = new BasicRef(BasicType.Text);

    [TestMethod]
    [DataRow("Builder", "builder")]
    [DataRow("OrderSaga", "order-saga")]
    [DataRow("Shop.HTTPServer", "shop-http-server")]
    [DataRow("My_Type", "my-type")]
    public void AComponentNamesItsPackage(string component, string package) => Assert.AreEqual(package, PhpTransformer.Package(component));

    [TestMethod]
    [DataRow("Shop.Orders", @"Shop\Orders")]
    [DataRow("Result", "Result")]
    public void AComponentNamesItsNamespace(string component, string expected) => Assert.AreEqual(expected, PhpTransformer.Namespace(component));

    [TestMethod]
    public void ARecordIsAReadonlyClassWithPromotedProperties()
    {
        var sources = Sources(new ProductType("Point", TypeShape.Record) { Fields = [new("Name", Text), new("Tags", new ListRef(Text))] });
        Assert.AreEqual("""
            <?php

            declare(strict_types=1);

            namespace Shapes;

            final readonly class Point
            {
                /**
                 * @param list<string> $tags
                 */
                public function __construct(public string $name, public array $tags) {}
            }

            """.ReplaceLineEndings("\n"), sources["src/Point.php"]);
    }

    [TestMethod]
    public void AStaticFunctionGivesNeverForATemplateOfItsClassThatNoParameterMentions()
    {
        var sources = Sources(new ProductType("Either", TypeShape.Class)
        {
            TypeParameters = ["T", "E"],
            Methods = [new("Left", [new("value", new ParameterRef("T"))], new DeclaredRef("Shapes", "Either", [new ParameterRef("T"), new ParameterRef("E")])) { IsStatic = true }]
        });
        StringAssert.Contains(sources["src/Either.php"], """
                /**
                 * @template T2
                 * @param T2 $value
                 * @return Either<T2, never>
                 */
                public static function left(mixed $value): Either
            """.ReplaceLineEndings("\n"));
    }

    [TestMethod]
    public void ATypeOfAnotherProductIsImportedUnlessItsNameIsTaken()
    {
        var sources = Sources(
            new ProductType("Result", TypeShape.Record) { Fields = [new("Inner", new DeclaredRef("Other", "Result", []))] },
            new ProductType("Holder", TypeShape.Record) { Fields = [new("Value", new DeclaredRef("Other", "Value", []))] });
        StringAssert.Contains(sources["src/Result.php"], @"public function __construct(public \Other\Result $inner) {}");
        StringAssert.Contains(sources["src/Holder.php"], "use Other\\Value;\n");
        StringAssert.Contains(sources["src/Holder.php"], "public function __construct(public Value $value) {}");
    }

    [TestMethod]
    public void AnInterfaceHasNoStaticFunction() =>
        Refuses("IShape.Create is static, which an interface of PHPStan cannot declare",
            new ProductType("IShape", TypeShape.Interface) { Methods = [new("Create", [], Text) { IsStatic = true }] });

    [TestMethod]
    public void AModuleHoldsOnlyStaticFunctions() =>
        Refuses("Shapes.Area is a function of a module that is not static",
            new ProductType("Shapes", TypeShape.Module) { Methods = [new("Area", [], Text)] });

    private static Dictionary<string, string> Sources(params ProductType[] types) =>
        new PhpTransformer().Project(new("Shapes", types)).ToDictionary(file => file.Path, file => file.Content);

    private static void Refuses(string reason, params ProductType[] types) =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Sources(types)).Message, reason);
}
