using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Modeling;
using RaC.Sdk;
using RaC.Scaffold.Files;
using RaC.Scaffold.Verification;
using RaC.Templates.CSharp;

namespace RaC.Scaffold.Tests;

/// <summary>
/// The C# transformer in both directions, on the real examples: C# → model, model → C#, and back. A projected product
/// must give the same model, and the specification must compile against it as it does against the real one. The small
/// fixtures of Result and Builder stand for the examples in the projection, and the library fixture holds every
/// construct of the model.
/// </summary>
[TestClass]
public sealed class CSharpTransformerTests
{
    private static readonly Dictionary<string, Specification> Specifications = new()
    {
        ["Result"] = new Result.Rac.ResultSpecification(),
        ["Builder"] = new Builder.Rac.BuilderSpecification(),
        ["Saga"] = new Saga.Rac.SagaSpecification()
    };

    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>The models are in Models/, so that a change of the model shows in a review as a change of text.</summary>
    [TestMethod]
    [DataRow("Result")]
    [DataRow("Builder")]
    [DataRow("Saga")]
    public void AProductIsReadAsAModel(string name) =>
        Assert.AreEqual(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Models", $"{name}.txt")).ReplaceLineEndings("\n"), ModelBuilder.Product(Specifications[name]).Describe());

    [TestMethod]
    [DataRow("Result")]
    [DataRow("Builder")]
    [DataRow("Saga")]
    public void AProjectedProductGivesTheSameModel(string name)
    {
        var model = ModelBuilder.Product(Specifications[name]);
        Assert.AreEqual(model.Describe(), ReadProjection(model, Project(name)).Describe());
    }

    [TestMethod]
    public void TheLibraryFixtureSurvivesTheRoundTrip()
    {
        var model = StandardFixtures.Library.Product!;
        var image = Compile("Library.CSharp", [.. new CSharpTransformer().Project(model).Select(file => file.Content)], []);
        Assert.AreEqual(model.Describe(), ReadProjection(model, [image]).Describe());
    }

    /// <summary>The specification of Builder declares builders, so the source generator of Builder.CSharp runs too.</summary>
    [TestMethod]
    [DataRow("Result")]
    [DataRow("Builder")]
    [DataRow("Saga")]
    public void TheSpecificationCompilesAgainstAProjectedProduct(string name)
    {
        var assembly = typeof(CSharpTransformerTests).Assembly;
        // A specification compiles the names of the products that it uses, as Builder.Rac does with those of Result.
        string[] resources = [.. assembly.GetManifestResourceNames().Where(resource => resource.StartsWith($"spec/{name}.", StringComparison.Ordinal)),
            .. ModelBuilder.Product(Specifications[name]).Dependencies.Select(component => $"spec/{component}.Names.cs")];
        var sources = resources.Select(resource => new StreamReader(assembly.GetManifestResourceStream(resource)!).ReadToEnd()).ToArray();
        Assert.IsGreaterThanOrEqualTo(2, sources.Length);
        IIncrementalGenerator[] generators = name == "Builder" ? [new Builder.CSharp.Generator.BuilderGenerator()] : [];
        Compile($"{name}.Rac", sources, [.. Project(name).Select(image => MetadataReference.CreateFromImage(image)), MetadataReference.CreateFromFile(typeof(Specification).Assembly.Location)], generators);
    }

    [TestMethod]
    public void AProjectedTypeIsOrdinaryCSharp()
    {
        Assert.AreEqual("""
            namespace Result.CSharp;

            public sealed record Result<T, E>
            {
                private Result() { }
                public bool IsOk => throw new NotImplementedException();
                public T Value => throw new NotImplementedException();
                public E Error => throw new NotImplementedException();
                public static Result<T, E> Ok(T @value) => throw new NotImplementedException();
                public static Result<T, E> Err(E error) => throw new NotImplementedException();
                public Result<U, E> Map<U>(Func<T, U> transform) => throw new NotImplementedException("Not implemented: RESULT:OP-MAP");
            }

            """.ReplaceLineEndings("\n"), new CSharpTransformer().Project(StandardFixtures.Result.Product!).Single().Content);
        var builder = new CSharpTransformer().Project(StandardFixtures.Builder.Product!).ToDictionary(file => file.Path, file => file.Content);
        Assert.AreEqual("namespace Builder.CSharp;\n\npublic sealed record Document(string Title, IReadOnlyList<string> Sections);\n", builder["Document.cs"]);
        Assert.AreEqual("namespace Builder.CSharp;\n\npublic enum BuildError { MissingTitle }\n", builder["BuildError.cs"]);
        StringAssert.StartsWith(builder["DocumentBuilder.cs"], "using Result.CSharp;\n\nnamespace Builder.CSharp;\n");
    }

    [TestMethod]
    public void EveryShapeSurvivesTheRoundTrip()
    {
        const string source = """
            namespace Shapes.CSharp;
            public interface INamed { string Name { get; } string? Nick { get; set; } void Rename(string name); }
            public enum Color { Red, Green }
            public sealed record Empty;
            public sealed record Plain { public int Count { get; init; } public string? Note { get; init; } }
            public sealed class Thing<T> : INamed
            {
                public Thing(T item, long size, double? ratio) => (Item, Size, Ratio) = (item, size, ratio);
                public T Item { get; }
                public T? Last { get; private set; }
                public long Size { get; set; }
                public double? Ratio { get; }
                public string Name => "";
                public string? Nick { get; set; }
                public void Rename(string name) { }
                public IReadOnlyList<string?>? Find(Func<T, string?> key, Action done, Action<Color, Empty?> each, Func<bool> stop) => null;
                public static Plain Make<U>(U @event, IReadOnlyList<U?> all) => new();
                public override string ToString() => "behaviour, not structure";
            }
            """;
        const string expected = """
            product Shapes

            enum Color
              Red
              Green

            record Empty
              new()

            interface INamed
              read Name: text
              write Nick: text?
              Rename(name: text)

            record Plain
              new()
              init Count: int32
              init Note: text?

            class Thing<T> : INamed
              new(item: T, size: int64, ratio: float64?)
              read Item: T
              read Last: T?
              write Size: int64
              read Ratio: float64?
              read Name: text
              write Nick: text?
              Rename(name: text)
              Find(key: (T) -> text?, done: () -> nothing, each: (Color, Empty?) -> nothing, stop: () -> bool): list<text?>?
              static Make<U>(event: U, all: list<U?>): Plain

            """;
        var model = ReadThing(Compile("Shapes.CSharp", [source], []));
        Assert.AreEqual(expected.ReplaceLineEndings("\n"), model.Describe());
        var projected = new CSharpTransformer().Project(model);
        Assert.AreEqual(model.Describe(), ReadThing(Compile("Shapes.CSharp", [.. projected.Select(file => file.Content)], [])).Describe());
    }

    [TestMethod]
    [DataRow("public int[,] A() => new int[0, 0];", "Thing.A uses System.Int32[,], which has no neutral type.")]
    [DataRow("public DateTime A => default;", "Thing.A uses System.DateTime, which has no neutral type.")]
    [DataRow("public int A;", "Thing has a public field.")]
    [DataRow("public void A(ref int b) { }", "Thing.A passes b by reference.")]
    [DataRow("public void A(int b = 1) { }", "Thing.A has a default value for b other than null or the empty value of its type.")]
    [DataRow("public void A<T>(T b) where T : struct { }", "Thing.A requires a struct for T.")]
    [DataRow("public void A(int b) { } public void A(string b) { }", "Thing has 2 members named A: Thing.A(Int32), Thing.A(String).")]
    [DataRow("public Odd A() => new();", "Odd extends System.EventArgs, which is neither a type of a product, an error, a list nor a map.")]
    [DataRow("public Value A() => new();", "Value is a struct.")]
    [DataRow("public Sparse A() => default;", "Sparse gives its names other values than 0, 1, 2 and so on.")]
    public void WhatTheModelCannotExpressIsNamed(string member, string problem)
    {
        var image = Compile("Shapes.CSharp", [$$"""
            namespace Shapes.CSharp;
            public class Odd : EventArgs;
            public readonly struct Value;
            public enum Sparse { One = 1 }
            public sealed class Thing { {{member}} }
            """], []);
        var error = Assert.ThrowsExactly<InvalidDataException>(() => ReadThing(image));
        StringAssert.Contains(error.Message, problem);
    }

    private static RaC.Scaffold.Model.ProductModel ReadThing(byte[] image)
    {
        var context = new AssemblyLoadContext("Shapes", isCollectible: true);
        try
        {
            var assembly = context.LoadFromStream(new MemoryStream(image));
            var subject = assembly.GetExportedTypes().Single(type => type.Name.StartsWith("Thing", StringComparison.Ordinal));
            return CSharpTransformer.Read(subject, new Dictionary<MethodInfo, string>());
        }
        finally { context.Unload(); }
    }

    /// <summary>
    /// Reads the projection of a model, the last of the images, after those of the products that it uses. The model gives
    /// the operations and the names, which the projection's own methods and types take.
    /// </summary>
    private static RaC.Scaffold.Model.ProductModel ReadProjection(RaC.Scaffold.Model.ProductModel model, byte[][] images)
    {
        var context = new AssemblyLoadContext(model.Name, isCollectible: true);
        try
        {
            var assemblies = images.Select(image => context.LoadFromStream(new MemoryStream(image))).ToArray();
            Type Find(string component, string name, int arity) => assemblies.Select(assembly => assembly.GetType($"{component}{CSharpTransformer.Suffix}.{name}{(arity > 0 ? $"`{arity}" : "")}"))
                .OfType<Type>().Single();
            static Type Framework(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(name)).OfType<Type>().First();
            var operations = new Dictionary<MethodInfo, string>();
            var names = new Dictionary<MemberInfo, string>();
            foreach (var type in model.Types)
            {
                if (type.Simulates != null)
                {
                    names[Framework(type.Simulates)] = type.Name;
                    continue;
                }
                var projected = Find(model.Name, type.CSharpName ?? type.Name, type.TypeParameters.Count);
                if (type.CSharpName != null) names[projected] = type.Name;
                // Overloads can have the same parameter names: the projection keeps the order of the methods.
                string Signature(string name, bool through, IEnumerable<string?> parameters) => $"{name}{(through ? " through" : "")}({string.Join(", ", parameters)})";
                var twins = projected.GetMethods(Declared).OrderBy(method => method.MetadataToken)
                    .ToLookup(method => Signature(method.Name.Split('.')[^1], method.IsPrivate, method.GetParameters().Select(parameter => parameter.Name)));
                var seen = new Dictionary<string, int>();
                foreach (var method in type.Methods)
                {
                    var signature = Signature(method.CSharpName ?? method.Name, method.Through != null, method.Parameters.Select(parameter => parameter.Name));
                    seen[signature] = seen.GetValueOrDefault(signature) + 1;
                    var twin = twins[signature].ElementAt(seen[signature] - 1);
                    if (method.CSharpName != null) names[twin] = method.Name;
                    if (method.Operation != null) operations[twin] = method.Operation;
                }
            }
            foreach (var declared in model.Types.SelectMany(type => type.Mentions()).SelectMany(type => type.All()).OfType<RaC.Scaffold.Model.DeclaredRef>().Where(type => type.CSharpName != null))
                names[declared.CSharpName!.StartsWith("global::", StringComparison.Ordinal) ? Framework(declared.CSharpName["global::".Length..])
                    : Find(declared.Component, declared.CSharpName, declared.Arguments.Count)] = declared.Name;
            return CSharpTransformer.Read(assemblies[^1].GetExportedTypes()[0], operations, names);
        }
        finally { context.Unload(); }
    }

    private static IReadOnlyList<PlannedFile> Sources(string name) => new CSharpTransformer().Project(ModelBuilder.Product(Specifications[name]));

    /// <summary>The compiled projection of a product, after those of the products that it uses.</summary>
    private static byte[][] Project(string name)
    {
        var images = new List<byte[]>();
        foreach (var component in ModelBuilder.Product(Specifications[name]).Dependencies.Append(name))
            images.Add(Compile(component + CSharpTransformer.Suffix, [.. Sources(component).Select(file => file.Content)], [.. images.Select(image => MetadataReference.CreateFromImage(image))]));
        return [.. images];
    }

    /// <summary>Compiles like a project of this repository: nullable, implicit usings, and warnings as errors.</summary>
    private static byte[] Compile(string assembly, string[] sources, MetadataReference[] references, IIncrementalGenerator[]? generators = null)
    {
        const string usings = "global using System; global using System.Collections.Generic; global using System.IO; global using System.Linq; " +
            "global using System.Net.Http; global using System.Threading; global using System.Threading.Tasks;";
        var framework = Directory.EnumerateFiles(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "System*.dll")
            .Where(file => !file.Contains(".Native.", StringComparison.Ordinal)).Select(file => MetadataReference.CreateFromFile(file));
        var parse = CSharpParseOptions.Default;
        Compilation compilation = CSharpCompilation.Create(assembly, sources.Append(usings).Select(source => CSharpSyntaxTree.ParseText(source, parse)), [.. framework, .. references],
            new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable, generalDiagnosticOption: ReportDiagnostic.Error));
        if (generators is { Length: > 0 })
        {
            CSharpGeneratorDriver.Create([.. generators.Select(generator => generator.AsSourceGenerator())], parseOptions: parse)
                .RunGeneratorsAndUpdateCompilation(compilation, out compilation, out var problems);
            Assert.IsEmpty(problems, string.Join('\n', problems));
        }
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        Assert.IsTrue(result.Success, $"{assembly}:\n{string.Join('\n', result.Diagnostics)}");
        return image.ToArray();
    }
}
