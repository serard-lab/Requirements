using System.Reflection;
using System.Security.Cryptography;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using RaC.Graph;

namespace RaC.Compiler;

public sealed class SourceIndex
{
    private readonly TraceGraph graph;
    private readonly Dictionary<string, PortableExecutableReference> references = [];
    private readonly Dictionary<string, AnalyzerFileReference> analyzers = [];
    private readonly List<string> loadFailures = [];
    private readonly Dictionary<string, string> symbols;
    public Dictionary<string, string> Sources { get; } = [];
    public List<Site> Sites { get; } = [];

    public SourceIndex(NativeCompiler compiler, string root, string configuration, string framework)
    {
        graph = compiler.Graph;
        symbols = compiler.Symbols.ToDictionary(p => Key(p.Key), p => p.Value);
        foreach (var assembly in compiler.Symbols.Keys.Select(s => s.Module.Assembly.GetName().Name!).Distinct())
        {
            var directory = assembly.EndsWith(".Tests", StringComparison.Ordinal) ? "tests" : ExampleDirectory(root, assembly);
            var manifest = Path.Combine(BuildFolder(root, directory, assembly, "obj", configuration, framework), "rac.inputs");
            Index(root, assembly, File.ReadAllLines(manifest));
        }
        foreach (var id in symbols.Values)
            if (!Sites.Any(site => site.Id == id && site.Declaration))
                throw new InvalidDataException($"No declaration found for {id}. Rebuild the solution.");
    }

    /// <summary>
    /// The folder, relative to the root, that holds an example's project. An example lives in a folder named after its
    /// family, such as examples/Builder for Builder.Rac. The C# projects of a family that has several are grouped in
    /// its .CSharp folder, such as examples/Builder/Builder.CSharp for Builder.CSharp and Builder.CSharp.Generator.
    /// </summary>
    public static string ExampleDirectory(string root, string assembly)
    {
        var family = assembly[..assembly.IndexOf('.')];
        var grouped = Path.Combine("examples", family, $"{family}.CSharp");
        return Directory.Exists(Path.Combine(root, grouped, assembly)) ? grouped : Path.Combine("examples", family);
    }

    /// <summary>
    /// Finds a project's bin or obj folder for the build that this process comes from. It is in the project,
    /// or under artifacts/ when the sources are read-only (see RaC.Toolchain).
    /// </summary>
    public static string BuildFolder(string root, string directory, string project, string kind, string configuration, string framework)
    {
        var artifacts = Path.Combine(root, "artifacts");
        return AppContext.BaseDirectory.StartsWith(artifacts + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(artifacts, kind, project, $"{configuration.ToLowerInvariant()}_{framework}")
            : Path.Combine(root, directory, project, kind, configuration, framework);
    }

    private void Index(string root, string assembly, string[] inputs)
    {
        var parse = new CSharpParseOptions(preprocessorSymbols: inputs.Where(s => !s.Contains('|')));
        var trees = new List<SyntaxTree>();
        var dependencies = new List<MetadataReference>();
        var generators = new List<ISourceGenerator>();
        foreach (var entry in inputs)
        {
            var parts = entry.Split('|');
            if (parts[0] == "A")
            {
                if (!analyzers.TryGetValue(parts[1], out var analyzer))
                {
                    analyzers[parts[1]] = analyzer = new AnalyzerFileReference(parts[1], AnalyzerLoader.Instance);
                    var file = parts[1];
                    analyzer.AnalyzerLoadFailed += (_, e) =>
                    {
                        if (e.ErrorCode != AnalyzerLoadFailureEventArgs.FailureErrorCode.NoAnalyzers)
                            loadFailures.Add(LoadFailure(file, e));
                    };
                }
                generators.AddRange(analyzer.GetGenerators(LanguageNames.CSharp));
                // A generator that does not load leaves its partial declarations incomplete, and the compilation would
                // then fail with an error that hides the cause, such as CS0115 on a member the generator writes.
                if (loadFailures.Count > 0)
                    throw new InvalidDataException($"{assembly}: {string.Join(Environment.NewLine, loadFailures)}");
            }
            if (parts[0] == "R")
            {
                if (!references.TryGetValue(parts[1], out var reference))
                    references[parts[1]] = reference = MetadataReference.CreateFromFile(parts[1]);
                dependencies.Add(reference);
            }
            if (parts[0] != "S") continue;
            var path = Path.GetRelativePath(root, parts[2]).Replace('\\', '/');
            var bytes = File.ReadAllBytes(parts[2]);
            var digest = Convert.ToHexString(SHA256.HashData(bytes));
            if (digest != parts[1]) throw new InvalidDataException($"Changed since compilation: {path}. Rebuild first.");
            // Compile SDK-provided entry points, but only expose repository sources to the editor.
            if (!path.Contains("/obj/") && !path.StartsWith("../", StringComparison.Ordinal) && !Path.IsPathRooted(path))
                Sources[path] = digest;
            using var stream = new MemoryStream(bytes);
            trees.Add(CSharpSyntaxTree.ParseText(Microsoft.CodeAnalysis.Text.SourceText.From(stream), parse, path));
        }
        Compilation compilation = CSharpCompilation.Create(assembly, trees, dependencies,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        // The generated files are compiled but not indexed: they are not in Sources.
        if (generators.Count > 0)
            CSharpGeneratorDriver.Create(generators.ToArray(), parseOptions: parse)
                .RunGeneratorsAndUpdateCompilation(compilation, out compilation, out _);
        var error = compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error);
        if (error != null) throw new InvalidDataException(error.ToString());

        foreach (var tree in trees.Where(t => Sources.ContainsKey(t.FilePath)))
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var syntax in tree.GetRoot().DescendantNodes())
            {
                switch (syntax)
                {
                    case BaseTypeDeclarationSyntax type:
                        Add(model.GetDeclaredSymbol(type), type.Identifier, true);
                        break;
                    case MethodDeclarationSyntax method:
                        Add(model.GetDeclaredSymbol(method), method.Identifier, true);
                        break;
                    case PropertyDeclarationSyntax property:
                        Add(model.GetDeclaredSymbol(property), property.Identifier, true);
                        break;
                    case ParameterSyntax parameter when parameter.Parent?.Parent is RecordDeclarationSyntax record:
                        Add(model.GetDeclaredSymbol(record)?.GetMembers(parameter.Identifier.ValueText)
                            .OfType<IPropertySymbol>().SingleOrDefault(), parameter.Identifier, true);
                        break;
                    case SimpleNameSyntax reference:
                        var target = Add(model.GetSymbolInfo(reference).Symbol, reference.Identifier, false);
                        if (target == null || graph[target].Kind is not ("operation" or "product")) break;
                        var owner = model.GetEnclosingSymbol(reference.SpanStart);
                        if (owner?.ContainingType == null) break;
                        if (!symbols.TryGetValue(Key(owner.OriginalDefinition), out var caller) ||
                            graph[caller].Kind != "test")
                            if (!symbols.TryGetValue(Key(owner.ContainingType.OriginalDefinition), out caller)) break;
                        if (graph[caller].Kind == "test" && graph[target].Kind == "operation" &&
                            (reference.Parent is InvocationExpressionSyntax ||
                             reference.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax }))
                            graph.Link(caller, "calls", target);
                        if (graph[caller].Kind == "product" && graph[target].Kind == "product" && caller != target)
                            graph.Link(caller, "usesType", target);
                        break;
                }
            }
        }
    }

    private string? Add(ISymbol? symbol, SyntaxToken token, bool declaration)
    {
        if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor }) symbol = symbol.ContainingType;
        if (symbol is not (INamedTypeSymbol or IMethodSymbol or IPropertySymbol)) return null;
        var key = Key(symbol.OriginalDefinition);
        if (!symbols.TryGetValue(key, out var id)) return null;
        var pos = token.GetLocation().GetLineSpan();
        Sites.Add(new(id, pos.Path, pos.StartLinePosition.Line, pos.StartLinePosition.Character,
            token.Span.Length, declaration));
        return id;
    }

    // Match open definitions, including the declaring assembly, arity and ordered parameter types.
    private static string Key(MemberInfo member)
    {
        var assembly = member.Module.Assembly.GetName().Name;
        if (member is Type type) return $"{assembly}:{type.FullName}";
        if (member is MethodInfo method)
        {
            var open = (MethodInfo)method.Module.ResolveMethod(method.MetadataToken)!;
            var args = open.GetParameters().Select(p => Signature(p.ParameterType));
            return $"{assembly}:{open.DeclaringType!.FullName}.{open.Name}`{open.GetGenericArguments().Length}({string.Join(",", args)})";
        }
        return $"{assembly}:{member.DeclaringType!.FullName}.{member.Name}";
    }

    private static string Signature(Type type)
    {
        if (type.IsGenericParameter) return (type.DeclaringMethod == null ? "!" : "!!") + type.GenericParameterPosition;
        if (type.IsByRef) return Signature(type.GetElementType()!) + "&";
        if (type.IsArray) return Signature(type.GetElementType()!) + "[]";
        if (!type.IsGenericType) return type.FullName!;
        return type.GetGenericTypeDefinition().FullName + "<" + string.Join(",", type.GenericTypeArguments.Select(Signature)) + ">";
    }

    private static string Key(ISymbol symbol)
    {
        var assembly = symbol.ContainingAssembly.Name;
        if (symbol is INamedTypeSymbol type) return $"{assembly}:{FullName(type)}";
        var key = $"{assembly}:{FullName(symbol.ContainingType)}.{symbol.MetadataName}";
        if (symbol is not IMethodSymbol method) return key;
        var args = method.Parameters.Select(p => Signature(p.Type) + (p.RefKind == RefKind.None ? "" : "&"));
        return $"{key}`{method.Arity}({string.Join(",", args)})";
    }

    /// <summary>
    /// Describes an analyzer that Roslyn could not load. An assembly without analyzers, such as a library that generators
    /// share, is reported too (NoAnalyzers), but is not a failure: Index does not record it.
    /// </summary>
    private static string LoadFailure(string path, AnalyzerLoadFailureEventArgs e)
    {
        var running = typeof(Compilation).Assembly.GetName().Version;
        var cause = e.ErrorCode == AnalyzerLoadFailureEventArgs.FailureErrorCode.ReferencesNewerCompiler
            ? $"it references Roslyn {e.ReferencedCompilerVersion}, newer than the Roslyn {running} of this process"
            : $"{e.ErrorCode}: {e.Message}" + (e.Exception == null ? "" : $" ({e.Exception.GetType().Name}: {e.Exception.Message})");
        return $"the analyzer {path} did not load{(e.TypeName == null ? "" : $" type {e.TypeName}")}: {cause}.";
    }

    /// <summary>Loads the analyzers of a build into this process. Only trusted builds are indexed, as for the specifications.</summary>
    private sealed class AnalyzerLoader : IAnalyzerAssemblyLoader
    {
        public static readonly AnalyzerLoader Instance = new();

        public void AddDependencyLocation(string fullPath) { }

        public Assembly LoadFromPath(string fullPath) => Assembly.LoadFrom(fullPath);
    }

    private static string FullName(INamedTypeSymbol type) => type.ContainingType != null
        ? FullName(type.ContainingType) + "+" + type.MetadataName
        : type.ContainingNamespace.ToDisplayString() + "." + type.MetadataName;

    private static string Signature(ITypeSymbol type) => type switch
    {
        ITypeParameterSymbol p => (p.TypeParameterKind == TypeParameterKind.Method ? "!!" : "!") + p.Ordinal,
        IArrayTypeSymbol a => Signature(a.ElementType) + "[]",
        INamedTypeSymbol n when n.IsGenericType => FullName(n) + "<" + string.Join(",", n.TypeArguments.Select(Signature)) + ">",
        INamedTypeSymbol n => FullName(n),
        _ => type.ToDisplayString()
    };
}
