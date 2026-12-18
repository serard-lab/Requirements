using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RaC.Graph;
using RaC.Ids;

namespace RaC.Frontend;

/// <summary>A problem found while reading a specification, at a zero-based position of a file relative to the root.</summary>
/// <param name="Id">RAC307 for a declaration that only running it could read, RAC300 for an invalid one.</param>
public sealed record RacDiagnostic(string Id, string Message, string File, int Line, int Column, int Length);

/// <summary>The navigation sites and the calls and type uses found in one file.</summary>
public sealed record TreeIndex(List<Site> Sites, List<Edge> Links);

/// <summary>The index of each file at its last read, by assembly and path, with a digest of its text.</summary>
public sealed class IndexCache
{
    public string Signature { get; set; } = "";
    public Dictionary<(string Assembly, string Path), (string Content, TreeIndex Index)> Trees { get; } = [];
}

/// <summary>What the static frontend reads from the sources: the structure of the trace, without any evidence.</summary>
public sealed class StaticModel
{
    public TraceGraph Graph { get; } = new();
    /// <summary>Repository sources of the indexed projects, with the digest that the build recorded.</summary>
    public Dictionary<string, string> Sources { get; } = new(StringComparer.Ordinal);
    public List<Site> Sites { get; } = [];
    public List<RacDiagnostic> Diagnostics { get; } = [];
    /// <summary>The symbol that each concept with a declaration stands for, in the compilation of its own project.</summary>
    public Dictionary<string, ISymbol> Declarations { get; } = new(StringComparer.Ordinal);
    /// <summary>
    /// A digest of each declaration's syntax without trivia, over all its parts: formatting and comments do not change it.
    /// </summary>
    public Dictionary<string, string> Digests { get; } = new(StringComparer.Ordinal);

    public bool HasErrors => Diagnostics.Count > 0;
}

/// <summary>
/// The static frontend: reads specifications, their products and their tests from Roslyn symbols, as RaC.Compiler's
/// NativeCompiler reads them by reflection, but without loading or running any of them.
/// </summary>
public static class StaticReader
{
    private static readonly Dictionary<string, string> Relations = new(StringComparer.Ordinal)
    {
        ["RaC.Sdk.ISatisfies`1"] = "satisfies", ["RaC.Sdk.IVerifies`1"] = "verifies",
        ["RaC.Sdk.IRequires`1"] = "requires", ["RaC.Sdk.IRequiresRequirement`1"] = "requires",
        ["RaC.Sdk.IRefines`1"] = "refines", ["RaC.Sdk.IDerivedFrom`1"] = "derivedFrom",
        ["RaC.Sdk.IPartOf`1"] = "partOf", ["RaC.Sdk.IAddresses`1"] = "addresses",
        ["RaC.Sdk.IDependsOn`1"] = "dependsOn", ["RaC.Sdk.IExcludes`1"] = "excludes",
        ["RaC.Sdk.IConflictsWith`1"] = "conflictsWith", ["RaC.Sdk.ISupersedes`1"] = "supersedes",
        ["RaC.Sdk.IConstrains`1"] = "constrains", ["RaC.Sdk.IControlledBy`1"] = "controlledBy",
        ["RaC.Sdk.IWhenEnabled`1"] = "whenEnabled", ["RaC.Sdk.IWhenDisabled`1"] = "whenDisabled"
    };

    /// <summary>The marker interface of each relation that a declaration carries, by relation name.</summary>
    public static IReadOnlyDictionary<string, string> Markers { get; } = Relations
        .Where(pair => pair.Key != "RaC.Sdk.IRequiresRequirement`1")
        .ToDictionary(pair => pair.Value, pair => pair.Key["RaC.Sdk.".Length..^2], StringComparer.Ordinal);

    /// <param name="cache">
    /// Keeps the navigation sites of each file between reads: a file whose text did not change is not bound again, as
    /// long as the same concepts are declared. rac lsp keeps one; the trace reads everything again.
    /// </param>
    public static async Task<StaticModel> ReadAsync(ManifestWorkspace workspace, bool requireNoErrors, IndexCache? cache = null,
        CancellationToken cancel = default)
    {
        var compilations = await workspace.CompileAsync(requireNoErrors, cancel);
        var reader = new Reader(workspace, compilations, cache);
        reader.Run(cancel);
        return reader.Model;
    }

    private sealed class Reader(ManifestWorkspace workspace, IReadOnlyList<(Project Project, Compilation Compilation)> compilations, IndexCache? cache)
    {
        public StaticModel Model { get; } = new();
        private TraceGraph Graph => Model.Graph;
        // Symbol key to concept ID, for every symbol that the graph names.
        private readonly Dictionary<string, string> ids = new(StringComparer.Ordinal);
        private readonly Dictionary<SyntaxTree, SemanticModel> models = [];

        // The semantic model of a tree, in the compilation of the project that holds it: a base type can come from another project.
        private SemanticModel ModelOf(SyntaxTree tree)
        {
            if (models.TryGetValue(tree, out var model)) return model;
            var compilation = compilations.First(c => c.Compilation.ContainsSyntaxTree(tree)).Compilation;
            return models[tree] = compilation.GetSemanticModel(tree);
        }

        public void Run(CancellationToken cancel)
        {
            var specs = new List<(INamedTypeSymbol Root, Compilation Compilation, string Prefix, List<INamedTypeSymbol> Types)>();
            foreach (var (_, compilation) in compilations)
                foreach (var type in SourceTypes(compilation.Assembly.GlobalNamespace))
                    if (type.GetAttributes().Any(a => SymbolKeys.IsSdk(a.AttributeClass, "RaC.Sdk.SpecAttribute")) &&
                        SymbolKeys.DerivesFrom(type, "RaC.Sdk.Specification"))
                        specs.Add((type, compilation, "", []));
            for (var i = 0; i < specs.Count; i++)
            {
                var (root, compilation, _, _) = specs[i];
                if (Format(root, "spec") is not { } prefix) continue;
                specs[i] = (root, compilation, prefix, Declare(root, compilation, prefix));
            }
            foreach (var (root, compilation, prefix, types) in specs)
                if (prefix.Length > 0) Connect(root, compilation, prefix, types);
            foreach (var (_, compilation) in compilations) RegisterTests(compilation);
            Index(cancel);

            try { Graph.Validate(); }
            catch (InvalidDataException error) { Report("RAC300", error.Message, (Location?)null); }
        }

        // Every type declared in the sources of an assembly, nested ones included.
        private static IEnumerable<INamedTypeSymbol> SourceTypes(INamespaceSymbol ns)
        {
            foreach (var member in ns.GetMembers())
                if (member is INamespaceSymbol child)
                    foreach (var type in SourceTypes(child)) yield return type;
                else if (member is INamedTypeSymbol type)
                    foreach (var nested in Nested(type)) yield return nested;
            static IEnumerable<INamedTypeSymbol> Nested(INamedTypeSymbol type)
            {
                if (!type.Locations.Any(l => l.IsInSource)) yield break;
                yield return type;
                foreach (var inner in type.GetTypeMembers())
                    foreach (var nested in Nested(inner)) yield return nested;
            }
        }

        private static bool Exported(INamedTypeSymbol type)
        {
            for (var current = type; current != null; current = current.ContainingType)
                if (current.DeclaredAccessibility != Accessibility.Public) return false;
            return true;
        }

        private string? Format(INamedTypeSymbol marker, string what)
        {
            if (!marker.IsSealed || marker.TypeKind != TypeKind.Class || marker.IsGenericType || !SymbolKeys.Implements(marker, "RaC.Sdk.IRacId"))
            {
                Report("RAC300", $"Expected a sealed, non-generic RaC ID marker for the {what} {marker.Name}.", marker);
                return null;
            }
            var kind = SymbolKeys.DerivesFrom(marker, "RaC.Sdk.Specification") ? RacIdKind.Specification
                : SymbolKeys.DerivesFrom(marker, "RaC.Sdk.Requirement") ? RacIdKind.Requirement
                : SymbolKeys.DerivesFrom(marker, "RaC.Sdk.AcceptanceId") ? RacIdKind.Criterion
                : RacIdKind.Other;
            try { return RacIdRule.Format(marker.Name, kind); }
            catch (ArgumentException error)
            {
                Report("RAC300", error.Message.Split(" (Parameter")[0], marker);
                return null;
            }
        }

        private bool Register(ISymbol symbol, string kind, string id, string? root)
        {
            var key = SymbolKeys.Key(symbol.OriginalDefinition);
            if (ids.ContainsKey(key) || Graph.Nodes.Any(n => n.Id == id))
            {
                Report("RAC300", $"Duplicate RaC ID {id} on {symbol.Name}.", symbol);
                return false;
            }
            Graph.Add(new(id, kind, symbol.Name));
            ids[key] = id;
            Model.Declarations[id] = symbol.OriginalDefinition;
            if (root != null && id != root) Graph.Link(root, "contains", id);
            return true;
        }

        private string? Id(ISymbol? symbol) =>
            symbol != null && ids.TryGetValue(SymbolKeys.Key(symbol.OriginalDefinition), out var id) ? id : null;

        private List<INamedTypeSymbol> Declare(INamedTypeSymbol root, Compilation compilation, string prefix)
        {
            var types = new List<INamedTypeSymbol>();
            if (!Register(root, "spec", prefix, null)) return types;
            if (Expression(root, "Subject", compilation) is TypeOfExpressionSyntax { } subjectSyntax &&
                ModelOf(subjectSyntax.SyntaxTree).GetTypeInfo(subjectSyntax.Type).Type is INamedTypeSymbol subject)
                Register(subject.OriginalDefinition, "product", $"{prefix}:PRODUCT", prefix);
            else Report("RAC307", $"{root.Name}.Subject must be typeof(...) of the product type, so that RaC reads it without running it.", Property(root, "Subject") ?? (ISymbol)root);

            foreach (var type in SourceTypes(root.ContainingAssembly.GlobalNamespace))
            {
                if (!Exported(type) || type.IsAbstract || type.IsStatic || type.TypeKind == TypeKind.Interface ||
                    !SymbolEqualityComparer.Default.Equals(type.ContainingNamespace, root.ContainingNamespace) ||
                    SymbolEqualityComparer.Default.Equals(type, root))
                    continue;
                if (SymbolKeys.DerivesFrom(type, "RaC.Sdk.Criterion"))
                {
                    if (IdOf(type) is not { } marker)
                    {
                        Report("RAC300", $"Missing criterion identity on {type.Name}: add [Id(typeof(AC_...))].", type);
                        continue;
                    }
                    if (!SymbolEqualityComparer.Default.Equals(marker.ContainingNamespace, root.ContainingNamespace) ||
                        !SymbolEqualityComparer.Default.Equals(marker.ContainingAssembly, root.ContainingAssembly))
                    {
                        Report("RAC300", $"Foreign acceptance identity on {type.Name}.", type);
                        continue;
                    }
                    if (Format(marker, "criterion") is { } criterion && Register(type, "test", $"{prefix}:TEST:{criterion}", prefix)) types.Add(type);
                }
                else if (SymbolKeys.DerivesFrom(type, "RaC.Sdk.Toggle"))
                {
                    if (Register(type, "toggle", $"{prefix}:TOGGLE:{type.MetadataName}", prefix)) types.Add(type);
                }
                else if (SymbolKeys.Implements(type, "RaC.Sdk.IRacId"))
                {
                    var kind = SymbolKeys.DerivesFrom(type, "RaC.Sdk.Requirement") ? "requirement"
                        : SymbolKeys.DerivesFrom(type, "RaC.Sdk.Feature") ? "feature"
                        : SymbolKeys.DerivesFrom(type, "RaC.Sdk.AcceptanceId") ? "criterion"
                        : SymbolKeys.DerivesFrom(type, "RaC.Sdk.Risk") ? "risk"
                        : SymbolKeys.DerivesFrom(type, "RaC.Sdk.Record") ? "artefact" : "precondition";
                    if (Format(type, kind) is { } local && Register(type, kind, $"{prefix}:{local}", prefix)) types.Add(type);
                }
            }
            DeclareOperations(root, compilation, prefix);
            return types;
        }

        // Operation.Bind(call, preconditions...).Named("ID").For<F>()... in the Operations list of the specification.
        private void DeclareOperations(INamedTypeSymbol root, Compilation compilation, string prefix)
        {
            var body = Expression(root, "Operations", compilation);
            IEnumerable<ExpressionSyntax> elements = body switch
            {
                CollectionExpressionSyntax collection when collection.Elements.All(e => e is ExpressionElementSyntax) =>
                    collection.Elements.Cast<ExpressionElementSyntax>().Select(e => e.Expression),
                ArrayCreationExpressionSyntax { Initializer: { } init } => init.Expressions,
                ImplicitArrayCreationExpressionSyntax { Initializer: { } init } => init.Expressions,
                _ => []
            };
            if (body == null || !elements.Any() && body is not CollectionExpressionSyntax { Elements.Count: 0 })
            {
                Report("RAC307", $"{root.Name}.Operations must list Operation.Bind(...) calls, so that RaC reads them without running them.",
                    Property(root, "Operations") ?? (ISymbol)root);
                return;
            }
            foreach (var element in elements)
            {
                var model = ModelOf(element.SyntaxTree);
                string? name = null;
                var features = new List<ITypeSymbol>();
                var current = element;
                InvocationExpressionSyntax? bind = null;
                while (current is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } call)
                {
                    var method = model.GetSymbolInfo(call).Symbol as IMethodSymbol;
                    if (method == null || !SymbolKeys.IsSdk(method.ContainingType, "RaC.Sdk.Operation")) break;
                    if (method.Name == "Bind" && method.IsStatic) { bind = call; break; }
                    if (method.Name == "For" && method.TypeArguments.Length == 1) features.Add(method.TypeArguments[0]);
                    else if (method.Name == "Named" && call.ArgumentList.Arguments.Count == 1 &&
                             model.GetConstantValue(call.ArgumentList.Arguments[0].Expression).Value is string named) name = named;
                    else break;
                    current = access.Expression;
                }
                var lambda = bind?.ArgumentList.Arguments.FirstOrDefault()?.Expression as LambdaExpressionSyntax;
                var target = lambda?.ExpressionBody is InvocationExpressionSyntax invocation ? model.GetSymbolInfo(invocation).Symbol as IMethodSymbol : null;
                if (bind == null || target == null)
                {
                    Report("RAC307", "An operation must be Operation.Bind(lambda calling the product's method), followed by .Named(\"...\") and .For<F>() only.", element);
                    continue;
                }
                var definition = (target.ReducedFrom ?? target).OriginalDefinition;
                var id = $"{prefix}:OP-{name ?? Regex.Replace(definition.Name, "(?<=[a-z0-9])(?=[A-Z])", "-").ToUpperInvariant()}";
                if (Graph.Nodes.Any(n => n.Id == id))
                {
                    Report("RAC300", $"Duplicate operation {id}. Name one of them with .Named(\"...\").", element);
                    continue;
                }
                Graph.Add(new(id, "operation", definition.Name));
                ids.TryAdd(SymbolKeys.Key(definition), id);
                Model.Declarations[id] = definition;
                if (Graph.Nodes.Any(n => n.Id == $"{prefix}:PRODUCT")) Graph.Link(id, "declaredOn", $"{prefix}:PRODUCT");
                foreach (var feature in features)
                    if (Id(feature) is { } featureId) Graph.Link(featureId, "boundTo", id);
                    else Report("RAC300", $"{feature.Name} is not a feature of {root.Name}.", element);
                foreach (var argument in bind.ArgumentList.Arguments.Skip(1))
                    if (argument.Expression is BaseObjectCreationExpressionSyntax creation && Id(model.GetTypeInfo(creation).Type) is { } pre)
                        Graph.Link(id, "assumes", pre);
                    else Report("RAC307", "A precondition must be a new instance of a precondition record of the specification.", argument);
            }
        }

        private void Connect(INamedTypeSymbol root, Compilation compilation, string prefix, List<INamedTypeSymbol> types)
        {
            foreach (var type in types)
            {
                var id = Id(type)!;
                if (SymbolKeys.DerivesFrom(type, "RaC.Sdk.Criterion"))
                {
                    if (Id(IdOf(type)) is not { } criterion)
                    {
                        Report("RAC300", $"{type.Name} names a criterion that is not declared in {root.Name}.", type);
                        continue;
                    }
                    Graph.Link(id, "checks", criterion);
                    id = criterion;
                    var feature = SymbolKeys.SdkBase(type, "RaC.Sdk.Criterion`1")?.TypeArguments[0];
                    if (Id(feature) is { } featureId) Graph.Link(id, "belongsTo", featureId);
                    else Report("RAC300", $"{type.Name} belongs to {feature?.Name ?? "no feature"}, which is not a feature of {root.Name}.", type);
                    if (SymbolKeys.Implements(type, "RaC.Sdk.ILatencyBinding"))
                    {
                        var process = SymbolKeys.SdkBase(type, "RaC.Sdk.LatencyMeasure`3")?.TypeArguments[2];
                        if (Id(process) is { } processId) Graph.Link(id, "exercises", processId);
                        else Report("RAC307", $"{type.Name} must derive from LatencyMeasure<F, R, P>, so that RaC reads its process without running it.", type);
                    }
                }
                foreach (var contract in type.AllInterfaces)
                    if (Relations.TryGetValue(SymbolKeys.FullName(contract.OriginalDefinition), out var relation) && SymbolKeys.IsSdk(contract, SymbolKeys.FullName(contract.OriginalDefinition)))
                    {
                        if (Id(contract.TypeArguments.Single()) is { } to) Graph.Link(id, relation, to);
                        else Report("RAC300", $"{type.Name} {relation} {contract.TypeArguments.Single().Name}, which is not declared in a specification.", type);
                    }
                if (SymbolKeys.DerivesFrom(type, "RaC.Sdk.Requirement"))
                    foreach (var (toggle, enabled) in Switches(type, compilation))
                        if (Id(toggle) is { } toggleId) Graph.Link(id, enabled ? "whenEnabled" : "whenDisabled", toggleId);
                        else Report("RAC300", $"{type.Name} applies when {toggle.Name}, which is not a toggle of {root.Name}.", type);
                if (SymbolKeys.DerivesFrom(type, "RaC.Sdk.Toggle") && Expression(type, "Read", compilation) is LambdaExpressionSyntax { ExpressionBody: { } read } &&
                    ModelOf(read.SyntaxTree).GetSymbolInfo(read).Symbol is { } member and (IPropertySymbol or IFieldSymbol) &&
                    read is MemberAccessExpressionSyntax or IdentifierNameSyntax)
                {
                    var context = member.ContainingType.OriginalDefinition;
                    var contextId = $"{prefix}:CONTEXT:{context.MetadataName}";
                    if (ids.TryAdd(SymbolKeys.Key(context), contextId))
                    {
                        Graph.Add(new(contextId, "context", context.MetadataName));
                        Model.Declarations[contextId] = context;
                    }
                    var memberId = $"{contextId}.{member.Name}";
                    if (ids.TryAdd(SymbolKeys.Key(member.OriginalDefinition), memberId))
                    {
                        Graph.Add(new(memberId, "property", member.Name));
                        Model.Declarations[memberId] = member.OriginalDefinition;
                    }
                    Graph.Link(memberId, "declaredOn", contextId);
                    Graph.Link(id, "reads", memberId);
                }
            }
        }

        // Applicability.Always, Applicability.When<T>(bool), .And<T>(bool) and with { ... }, with constant arguments.
        private IEnumerable<(ITypeSymbol Toggle, bool Enabled)> Switches(INamedTypeSymbol requirement, Compilation compilation)
        {
            var declared = Declaring(requirement, "Applicability");
            if (declared == null) return [];
            var body = Expression(declared, "Applicability", compilation);
            var model = body == null ? null : ModelOf(body.SyntaxTree);
            var found = new List<(ITypeSymbol, bool)>();
            bool Read(ExpressionSyntax expression)
            {
                switch (expression)
                {
                    case ParenthesizedExpressionSyntax inner: return Read(inner.Expression);
                    case WithExpressionSyntax with: return Read(with.Expression);
                    case MemberAccessExpressionSyntax when model!.GetSymbolInfo(expression).Symbol is IPropertySymbol { Name: "Always" } always &&
                                                         SymbolKeys.IsSdk(always.ContainingType, "RaC.Sdk.Applicability"):
                        return true;
                    case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } call
                        when model!.GetSymbolInfo(call).Symbol is IMethodSymbol { Name: "When" or "And", TypeArguments.Length: 1 } method &&
                             SymbolKeys.IsSdk(method.ContainingType, "RaC.Sdk.Applicability"):
                        var enabled = true;
                        if (call.ArgumentList.Arguments.Count == 1)
                        {
                            if (model!.GetConstantValue(call.ArgumentList.Arguments[0].Expression).Value is not bool constant) return false;
                            enabled = constant;
                        }
                        found.Add((method.TypeArguments[0], enabled));
                        return method.Name == "When" || Read(access.Expression);
                    default: return false;
                }
            }
            if (body == null || !Read(body))
            {
                var message = $"{requirement.Name}.Applicability must be Applicability.Always or Applicability.When<T>(...).And<T>(...) with constant arguments, so that RaC reads it without running it.";
                if (body != null) Report("RAC307", message, body);
                else Report("RAC307", message, Property(declared, "Applicability"));
                return [];
            }
            return found;
        }

        // The type that declares a property, from the type up through its base types in the sources. Null when the
        // declaration that applies is RaC.Sdk's own default.
        private static INamedTypeSymbol? Declaring(INamedTypeSymbol type, string property)
        {
            for (var current = type; current != null; current = current.BaseType)
                if (current.GetMembers(property).OfType<IPropertySymbol>().Any())
                    return current.Locations.Any(l => l.IsInSource) ? current : null;
            return null;
        }

        private static IPropertySymbol? Property(INamedTypeSymbol type, string name) =>
            type.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();

        // The expression that a property of a type returns: => expression, a getter that returns it, or an initializer.
        private static ExpressionSyntax? Expression(INamedTypeSymbol type, string name, Compilation compilation)
        {
            var owner = Declaring(type, name) ?? type;
            foreach (var reference in Property(owner, name)?.DeclaringSyntaxReferences ?? [])
                if (reference.GetSyntax() is PropertyDeclarationSyntax property)
                {
                    if (property.ExpressionBody != null) return property.ExpressionBody.Expression;
                    if (property.Initializer != null) return property.Initializer.Value;
                    var getter = property.AccessorList?.Accessors.FirstOrDefault(a => a.IsKind(SyntaxKind.GetAccessorDeclaration));
                    if (getter?.ExpressionBody != null) return getter.ExpressionBody.Expression;
                    if (getter?.Body?.Statements is [ReturnStatementSyntax { Expression: { } returned }]) return returned;
                }
            return null;
        }

        private static INamedTypeSymbol? IdOf(ISymbol symbol) =>
            symbol.GetAttributes().FirstOrDefault(a => SymbolKeys.IsSdk(a.AttributeClass, "RaC.Sdk.IdAttribute"))
                ?.ConstructorArguments.FirstOrDefault().Value as INamedTypeSymbol;

        // Test methods that name a criterion with [Id(typeof(AC_...))], in any project.
        private void RegisterTests(Compilation compilation)
        {
            foreach (var type in SourceTypes(compilation.Assembly.GlobalNamespace))
                foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
                {
                    if (method.MethodKind != MethodKind.Ordinary || Id(IdOf(method)) is not { } criterion || Graph[criterion].Kind != "criterion") continue;
                    var root = Graph.In(criterion).Single(e => e.Relation == "contains").From;
                    var id = $"{root}:TEST:{compilation.AssemblyName}:{SymbolKeys.FullName(type)}.{method.Name}";
                    if (!Register(method, "test", id, root)) continue;
                    Graph.Link(id, "checks", criterion);
                }
        }

        // Every declaration of, and reference to, a named symbol in the repository sources of the projects that declare
        // them: the navigation sites. Tests calling operations give calls, and products naming each other's types usesType.
        private void Index(CancellationToken cancel)
        {
            var assemblies = ids.Keys.Select(key => key[..key.IndexOf(':')]).ToHashSet(StringComparer.Ordinal);
            // Another set of concepts can change what any name refers to: every file is read again.
            var signature = string.Join("\n", ids.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value + "=" + Graph[p.Value].Kind));
            if (cache != null && cache.Signature != signature)
            {
                cache.Trees.Clear();
                cache.Signature = signature;
            }
            // Only a name spelled like a named symbol can resolve to one: the semantic model is asked about those only.
            var names = Model.Declarations.Values.Select(symbol => symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } ? symbol.ContainingType.Name : symbol.Name)
                .ToHashSet(StringComparer.Ordinal);
            // var names the type that it infers, as a reference to it.
            names.Add("var");
            foreach (var (project, compilation) in compilations)
            {
                if (!assemblies.Contains(compilation.AssemblyName!)) continue;
                var manifest = workspace.Manifests[project.Id];
                var sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var source in manifest.Sources)
                    if (workspace.IsRepositorySource(source.Path))
                    {
                        Model.Sources[workspace.Relative(source.Path)] = source.Digest;
                        sources.Add(Path.GetFullPath(source.Path));
                    }
                // Only the project's own files: the trees that source generators add are compiled but not indexed.
                foreach (var tree in compilation.SyntaxTrees)
                {
                    if (!Path.IsPathRooted(tree.FilePath) || !sources.Contains(Path.GetFullPath(tree.FilePath))) continue;
                    var key = (compilation.AssemblyName!, tree.FilePath);
                    var content = Convert.ToHexString(tree.GetText(cancel).GetContentHash().AsSpan());
                    if (cache == null || !cache.Trees.TryGetValue(key, out var found) || found.Content != content)
                    {
                        found = (content, IndexTree(compilation, tree, names, cancel));
                        if (cache != null) cache.Trees[key] = found;
                    }
                    Model.Sites.AddRange(found.Index.Sites);
                    foreach (var edge in found.Index.Links) Graph.Link(edge.From, edge.Relation, edge.To);
                }
            }
            foreach (var (id, symbol) in Model.Declarations) Model.Digests[id] = Digest(symbol, cancel);
        }

        private TreeIndex IndexTree(Compilation compilation, SyntaxTree tree, HashSet<string> names, CancellationToken cancel)
        {
            var index = new TreeIndex([], []);
            var model = compilation.GetSemanticModel(tree);
            string? Add(ISymbol? symbol, SyntaxToken token, bool declaration) => Site(index, symbol, token, declaration);
            foreach (var syntax in tree.GetRoot(cancel).DescendantNodes())
            {
                switch (syntax)
                {
                    case BaseTypeDeclarationSyntax type:
                        Add(model.GetDeclaredSymbol(type, cancel), type.Identifier, true);
                        break;
                    case MethodDeclarationSyntax method:
                        Add(model.GetDeclaredSymbol(method, cancel), method.Identifier, true);
                        break;
                    case PropertyDeclarationSyntax property:
                        Add(model.GetDeclaredSymbol(property, cancel), property.Identifier, true);
                        break;
                    case ParameterSyntax parameter when parameter.Parent?.Parent is RecordDeclarationSyntax record:
                        Add(model.GetDeclaredSymbol(record, cancel)?.GetMembers(parameter.Identifier.ValueText)
                            .OfType<IPropertySymbol>().SingleOrDefault(), parameter.Identifier, true);
                        break;
                    case SimpleNameSyntax reference when names.Contains(reference.Identifier.ValueText):
                        var target = Add(model.GetSymbolInfo(reference, cancel).Symbol, reference.Identifier, false);
                        if (target == null || Graph[target].Kind is not ("operation" or "product")) break;
                        var owner = model.GetEnclosingSymbol(reference.SpanStart, cancel);
                        if (owner?.ContainingType == null) break;
                        if (Id(owner) is not { } caller || Graph[caller].Kind != "test")
                            if (Id(owner.ContainingType) is not { } containing) break;
                            else caller = containing;
                        if (Graph[caller].Kind == "test" && Graph[target].Kind == "operation" &&
                            (reference.Parent is InvocationExpressionSyntax ||
                             reference.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax }))
                            index.Links.Add(new(caller, "calls", target));
                        if (Graph[caller].Kind == "product" && Graph[target].Kind == "product" && caller != target)
                            index.Links.Add(new(caller, "usesType", target));
                        break;
                }
            }
            return index;
        }

        private string? Site(TreeIndex index, ISymbol? symbol, SyntaxToken token, bool declaration)
        {
            if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor }) symbol = symbol.ContainingType;
            if (symbol is not (INamedTypeSymbol or IMethodSymbol or IPropertySymbol)) return null;
            if (!ids.TryGetValue(SymbolKeys.Key(symbol.OriginalDefinition), out var id)) return null;
            var position = token.GetLocation().GetLineSpan();
            index.Sites.Add(new(id, workspace.Relative(position.Path), position.StartLinePosition.Line, position.StartLinePosition.Character,
                token.Span.Length, declaration));
            return id;
        }

        private static string Digest(ISymbol symbol, CancellationToken cancel)
        {
            var text = new StringBuilder();
            foreach (var reference in symbol.DeclaringSyntaxReferences.OrderBy(r => r.SyntaxTree.FilePath, StringComparer.Ordinal).ThenBy(r => r.Span.Start))
                foreach (var token in reference.GetSyntax(cancel).DescendantTokens())
                    text.Append(token.Text).Append(' ');
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
        }

        private void Report(string id, string message, ISymbol? symbol) =>
            Report(id, message, symbol?.Locations.FirstOrDefault(l => l.IsInSource));

        private void Report(string id, string message, SyntaxNode node) => Report(id, message, node.GetLocation());

        private void Report(string id, string message, Location? location)
        {
            if (location is not { IsInSource: true })
            {
                Model.Diagnostics.Add(new(id, message, "", 0, 0, 0));
                return;
            }
            var span = location.GetLineSpan();
            Model.Diagnostics.Add(new(id, message, workspace.Relative(span.Path), span.StartLinePosition.Line,
                span.StartLinePosition.Character, location.SourceSpan.Length));
        }
    }
}
