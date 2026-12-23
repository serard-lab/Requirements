using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace RaC.Frontend;

/// <summary>Where a value is written, so that an edit can replace it and nothing else.</summary>
/// <param name="Path">The full path of the file.</param>
/// <param name="Start">The offset in the text of the document, as Roslyn reads it: without a byte order mark, with its own line ends.</param>
/// <param name="Line">From 0.</param>
/// <param name="Column">From 0.</param>
/// <param name="IsString">Whether it is a string literal, written again with quotes. Otherwise it is the name of an enumeration member.</param>
public sealed record ValuePlace(string Path, int Start, int Length, int Line, int Column, bool IsString);

/// <summary>A field of a concept, as its sources write it.</summary>
/// <param name="Value">The value, or null when only running the code would give it.</param>
/// <param name="Place">Where the value is written, when an edit can replace it. Null when the class does not write it, or writes it as an expression.</param>
/// <param name="Declared">Whether the sources declare the property, or its argument: false for the default of RaC.Sdk, or a name that the class gives.</param>
/// <param name="Note">Why the value cannot be read, or cannot be replaced.</param>
public sealed record SourceField(string? Value, ValuePlace? Place, bool Declared, string? Note = null);

/// <summary>A concept with its fields, read from the sources without running them.</summary>
/// <param name="Location">Where its class is declared, as file(line,column) from the root of the workspace, from 1.</param>
/// <param name="Type">Its class: the criterion class for a criterion.</param>
public sealed record ConceptFields(string Id, string Kind, IReadOnlyDictionary<string, SourceField> Fields, string? Location, INamedTypeSymbol? Type);

/// <summary>
/// Reads the fields of the requirements of a specification from the syntax of their classes, with the place of each
/// value: the statement, the title, the kind and the quality that the base class gives, the classification, the
/// lifecycle, the version and the reason of the intent. What only running the code would give is unknown, with a
/// RAC307 information, never a guess. The names of the fields are those of a requirement document.
/// </summary>
public static class RequirementFields
{
    public const string Name = "name", Text = "text", ShortName = "shortName", Kind = "kind", Quality = "quality",
        Level = "level", Priority = "priority", Status = "status", Version = "version", Rationale = "rationale";

    // The kind and the quality that the requirement classes of RaC.Sdk seal, by their metadata name.
    private static readonly Dictionary<string, (string Kind, string? Quality)> Bases = new(StringComparer.Ordinal)
    {
        ["RaC.Sdk.FunctionalRequirement"] = ("Functional", null), ["RaC.Sdk.ConstraintRequirement"] = ("Constraint", null),
        ["RaC.Sdk.InterfaceRequirement"] = ("Interface", null), ["RaC.Sdk.PortableOracleRequirement"] = ("Constraint", null),
        ["RaC.Sdk.QualityRequirement"] = ("Quality", null), ["RaC.Sdk.ReliabilityRequirement"] = ("Quality", "Reliability"),
        ["RaC.Sdk.RecoveryRequirement"] = ("Quality", "Reliability"), ["RaC.Sdk.SecurityRequirement"] = ("Quality", "Security"),
        ["RaC.Sdk.AvailabilityRequirement"] = ("Quality", "Availability"), ["RaC.Sdk.PerformanceRequirement"] = ("Quality", "Performance"),
        ["RaC.Sdk.ThroughputRequirement"] = ("Quality", "Performance"), ["RaC.Sdk.LatencyRequirement"] = ("Quality", "Performance")
    };

    /// <summary>The lifecycle that RaC.Sdk's Requirement gives when a class does not override it.</summary>
    public const string DefaultLifecycle = "Active";

    /// <summary>The fields of the concepts that a specification contains: its requirements, criteria and features, and the others by name.</summary>
    /// <param name="spec">The prefix of the specification, such as SAGA.</param>
    /// <returns>The concepts in the order of their IDs, and a RAC307 information for each value that only running the code would give.</returns>
    public static async Task<(IReadOnlyList<ConceptFields> Concepts, IReadOnlyList<RacDiagnostic> Notes)> ReadAsync(ManifestWorkspace workspace, StaticModel model, string spec,
        CancellationToken cancel = default)
    {
        var reader = new Reader(workspace);
        var concepts = new List<ConceptFields>();
        foreach (var node in model.Graph.Out(spec).Where(edge => edge.Relation == "contains").Select(edge => model.Graph[edge.To]).OrderBy(node => node.Id, StringComparer.Ordinal))
        {
            var local = node.Id[(spec.Length + 1)..];
            var fields = new Dictionary<string, SourceField>(StringComparer.Ordinal);
            INamedTypeSymbol? type = null;
            switch (node.Kind)
            {
                case "requirement" when model.Declarations.GetValueOrDefault(node.Id) is INamedTypeSymbol requirement:
                    type = requirement;
                    await reader.RequirementAsync(requirement, local, fields, cancel);
                    break;
                case "criterion" when model.Declarations.GetValueOrDefault(node.Id) is INamedTypeSymbol criterion:
                    type = criterion;
                    fields[Name] = new(Title(criterion, local), null, false, "The title of a criterion is its class name, after its ID.");
                    fields[ShortName] = new(local, null, false);
                    fields[Text] = await reader.ArgumentAsync(criterion, "How", cancel);
                    break;
                case "feature" when model.Declarations.GetValueOrDefault(node.Id) is INamedTypeSymbol feature:
                    type = feature;
                    fields[Name] = await reader.StringAsync(feature, "Title", cancel);
                    break;
                default:
                    type = model.Declarations.GetValueOrDefault(node.Id) as INamedTypeSymbol;
                    fields[Name] = new(node.Name, null, false);
                    break;
            }
            concepts.Add(new(node.Id, node.Kind, fields, reader.Location(type), type));
        }
        return (concepts, reader.Notes);
    }

    /// <summary>The title that RaC.Sdk gives a class that does not override it: its name after the ID, with spaces for _.</summary>
    public static string Title(INamedTypeSymbol type, string local) =>
        type.Name.Length > local.Length + 1 ? type.Name[(local.Length + 1)..].Replace('_', ' ') : type.Name;

    private sealed class Reader(ManifestWorkspace workspace)
    {
        private readonly Dictionary<SyntaxTree, SemanticModel?> semantics = [];

        public List<RacDiagnostic> Notes { get; } = [];

        private async Task<SemanticModel?> SemanticAsync(SyntaxNode node, CancellationToken cancel)
        {
            if (semantics.TryGetValue(node.SyntaxTree, out var found)) return found;
            var document = workspace.Solution.GetDocument(node.SyntaxTree);
            return semantics[node.SyntaxTree] = document == null ? null : await document.GetSemanticModelAsync(cancel);
        }

        public string? Location(ISymbol? symbol)
        {
            if (symbol?.Locations.FirstOrDefault(location => location.IsInSource) is not { } location) return null;
            var span = location.GetLineSpan();
            return $"{workspace.Relative(span.Path)}({span.StartLinePosition.Line + 1},{span.StartLinePosition.Character + 1})";
        }

        private static ValuePlace Place(SyntaxNodeOrToken node, bool isString)
        {
            var span = node.GetLocation()!.GetLineSpan();
            return new(node.SyntaxTree!.FilePath, node.Span.Start, node.Span.Length, span.StartLinePosition.Line, span.StartLinePosition.Character, isString);
        }

        private void Unread(string message, SyntaxNode node)
        {
            var span = node.GetLocation().GetLineSpan();
            Notes.Add(new("RAC307", message, workspace.Relative(span.Path), span.StartLinePosition.Line, span.StartLinePosition.Character, node.Span.Length));
        }

        public async Task RequirementAsync(INamedTypeSymbol type, string local, Dictionary<string, SourceField> fields, CancellationToken cancel)
        {
            fields[Name] = PropertySyntax.Declaring(type, "Title") != null ? await StringAsync(type, "Title", cancel)
                : new(Title(type, local), null, false, "The class does not override Title: its title is its name after the ID.");
            fields[ShortName] = new(local, null, false, "The ID of a requirement is the start of its class name.");
            fields[Text] = await StringAsync(type, "Statement", cancel);
            var (kind, quality) = await KindAsync(type, cancel);
            fields[Kind] = kind;
            if (quality != null) fields[Quality] = quality;
            foreach (var (field, value) in await ClassificationAsync(type, cancel)) fields[field] = value;
            fields[Status] = PropertySyntax.Expression(type, "Lifecycle") is { } lifecycle ? await MemberAsync(lifecycle, "RaC.Sdk.Lifecycle", cancel)
                : new(DefaultLifecycle, null, false);
            if (PropertySyntax.Expression(type, "Version") is { } version) fields[Version] = await VersionAsync(version, cancel);
            if (PropertySyntax.Expression(type, "Intent") is { } intent) fields[Rationale] = await ArgumentAsync(intent, "Why", cancel);
        }

        // A string that a property returns: a literal is replaced in place; a constant expression is read and not replaced.
        public async Task<SourceField> StringAsync(INamedTypeSymbol type, string property, CancellationToken cancel) =>
            PropertySyntax.Expression(type, property) is { } expression ? await StringAsync(expression, $"{type.Name}.{property}", cancel)
                : new(null, null, false, $"{type.Name}.{property} has no expression that RaC reads.");

        private async Task<SourceField> StringAsync(ExpressionSyntax expression, string what, CancellationToken cancel)
        {
            var semantic = await SemanticAsync(expression, cancel);
            if (semantic?.GetConstantValue(expression, cancel) is not { HasValue: true, Value: string value })
            {
                Unread($"{what} must be a constant string, so that RaC reads it without running it.", expression);
                return new(null, null, true, $"{what} is not a constant string: only running it gives its value.");
            }
            return expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)
                ? new(value, Place(literal.Token, isString: true), true)
                : new(value, null, true, $"{what} is a constant expression, not one string literal.");
        }

        // An enumeration member of RaC.Sdk, such as Priority.Could: its name is replaced in place.
        private async Task<SourceField> MemberAsync(ExpressionSyntax expression, string enumeration, CancellationToken cancel)
        {
            var semantic = await SemanticAsync(expression, cancel);
            if (semantic?.GetSymbolInfo(expression, cancel).Symbol is IFieldSymbol { ContainingType: { } type } member && SymbolKeys.IsSdk(type, enumeration))
            {
                var name = expression switch { MemberAccessExpressionSyntax access => (SyntaxNode)access.Name, _ => expression };
                return new(member.Name, name is SimpleNameSyntax simple ? Place(simple.Identifier, isString: false) : null, true);
            }
            Unread($"{expression} must be a member of {enumeration}, so that RaC reads it without running it.", expression);
            return new(null, null, true, $"{expression} is not a member of {enumeration}: only running it gives its value.");
        }

        // Kind and Quality: what a class of the sources overrides, or else what a requirement class of RaC.Sdk seals.
        private async Task<(SourceField Kind, SourceField? Quality)> KindAsync(INamedTypeSymbol type, CancellationToken cancel)
        {
            (string Kind, string? Quality)? sealedBy = null;
            for (var current = type.BaseType; current != null && sealedBy == null; current = current.BaseType)
                if (current.ContainingAssembly?.Name == "RaC.Sdk" && Bases.TryGetValue(SymbolKeys.FullName(current.OriginalDefinition), out var found)) sealedBy = found;
            var kind = PropertySyntax.Declaring(type, "Kind") != null && PropertySyntax.Expression(type, "Kind") is { } written ? await MemberAsync(written, "RaC.Sdk.Kind", cancel)
                : new(sealedBy?.Kind, null, false, "The base class of the requirement gives its kind.");
            SourceField? quality = PropertySyntax.Declaring(type, "Quality") != null && PropertySyntax.Expression(type, "Quality") is { } chosen ? await MemberAsync(chosen, "RaC.Sdk.Quality", cancel)
                : sealedBy?.Quality is { } sealedQuality ? new(sealedQuality, null, false, "The base class of the requirement gives its quality.") : null;
            return (kind, quality);
        }

        // new(Level.Software, Priority.Could): each argument by its parameter, positional or named; a missing one is the default of the parameter.
        private async Task<IEnumerable<(string Field, SourceField Value)>> ClassificationAsync(INamedTypeSymbol type, CancellationToken cancel)
        {
            var expression = PropertySyntax.Expression(type, "Classification");
            var semantic = expression == null ? null : await SemanticAsync(expression, cancel);
            var constructor = expression != null ? semantic?.GetSymbolInfo(expression, cancel).Symbol as IMethodSymbol
                : type.GetMembers().OfType<IPropertySymbol>().Concat(Bases(type)).FirstOrDefault(property => property.Name == "Classification")?.Type.GetMembers(".ctor").OfType<IMethodSymbol>()
                    .FirstOrDefault(candidate => candidate.Parameters.Any(parameter => parameter.Name == "Level"));
            if (constructor == null || expression is not (null or BaseObjectCreationExpressionSyntax))
            {
                if (expression != null) Unread($"{type.Name}.Classification must be new(Level..., Priority...) with members of their enumerations, so that RaC reads it without running it.", expression);
                return [(Level, new(null, null, true, "The classification is not new(...): only running it gives it.")), (Priority, new(null, null, true, "The classification is not new(...): only running it gives it."))];
            }
            var arguments = (expression as BaseObjectCreationExpressionSyntax)?.ArgumentList?.Arguments ?? [];
            var result = new List<(string, SourceField)>();
            foreach (var (field, parameter, enumeration) in new[] { (Level, "Level", "RaC.Sdk.Level"), (Priority, "Priority", "RaC.Sdk.Priority") })
            {
                var index = constructor.Parameters.IndexOf(constructor.Parameters.FirstOrDefault(candidate => candidate.Name == parameter)!);
                var argument = arguments.FirstOrDefault(argument => argument.NameColon?.Name.Identifier.ValueText == parameter)
                    ?? (index >= 0 && index < arguments.Count && arguments[index].NameColon == null ? arguments[index] : null);
                if (argument != null) result.Add((field, await MemberAsync(argument.Expression, enumeration, cancel)));
                else if (index >= 0 && constructor.Parameters[index] is { HasExplicitDefaultValue: true } declared && declared.Type is INamedTypeSymbol { TypeKind: TypeKind.Enum } kind)
                    result.Add((field, new(kind.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(member => Equals(member.ConstantValue, declared.ExplicitDefaultValue))?.Name, null, false,
                        expression == null ? "The class does not override Classification: RaC.Sdk gives the default." : $"The classification does not give {parameter}: RaC.Sdk gives the default.")));
            }
            return result;

            static IEnumerable<IPropertySymbol> Bases(INamedTypeSymbol type)
            {
                for (var current = type.BaseType; current != null; current = current.BaseType)
                    foreach (var property in current.GetMembers().OfType<IPropertySymbol>()) yield return property;
            }
        }

        // new(1, 2) or new Version(1, 2, 3) with constant numbers.
        private async Task<SourceField> VersionAsync(ExpressionSyntax expression, CancellationToken cancel)
        {
            var semantic = await SemanticAsync(expression, cancel);
            if (expression is LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression }) return new(null, null, true);
            if (expression is BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: { Count: >= 2 and <= 4 } arguments } &&
                arguments.Select(argument => semantic?.GetConstantValue(argument.Expression, cancel)).ToArray() is var values && values.All(value => value is { HasValue: true, Value: int }))
                return new(string.Join('.', values.Select(value => (int)value!.Value.Value!)), null, true, "A version is changed in the source.");
            Unread("Version must be new(major, minor[, build]) with constant numbers, so that RaC reads it without running it.", expression);
            return new(null, null, true, "The version is not new(...) with constant numbers: only running it gives it.");
        }

        // A string argument of a creation, by its parameter: new(Why: "...") or the record's base, AcceptanceId("...", ...).
        public async Task<SourceField> ArgumentAsync(INamedTypeSymbol type, string parameter, CancellationToken cancel)
        {
            foreach (var reference in type.DeclaringSyntaxReferences)
                if (await reference.GetSyntaxAsync(cancel) is TypeDeclarationSyntax { BaseList.Types: var types } &&
                    types.OfType<PrimaryConstructorBaseTypeSyntax>().FirstOrDefault() is { } primary)
                    return await ArgumentAsync(primary, primary.ArgumentList, parameter, cancel);
            return new(null, null, false, $"{type.Name} gives no {parameter} that RaC reads.");
        }

        public async Task<SourceField> ArgumentAsync(ExpressionSyntax expression, string parameter, CancellationToken cancel) =>
            expression is BaseObjectCreationExpressionSyntax { ArgumentList: { } list } ? await ArgumentAsync(expression, list, parameter, cancel)
                : new(null, null, true, $"{expression} is not new(...): only running it gives {parameter}.");

        private async Task<SourceField> ArgumentAsync(SyntaxNode call, ArgumentListSyntax list, string parameter, CancellationToken cancel)
        {
            var semantic = await SemanticAsync(call, cancel);
            var method = semantic?.GetSymbolInfo(call, cancel).Symbol as IMethodSymbol;
            var index = method?.Parameters.IndexOf(method.Parameters.FirstOrDefault(candidate => candidate.Name == parameter)!) ?? -1;
            var argument = list.Arguments.FirstOrDefault(argument => argument.NameColon?.Name.Identifier.ValueText == parameter)
                ?? (index >= 0 && index < list.Arguments.Count && list.Arguments[index].NameColon == null ? list.Arguments[index] : null);
            return argument == null ? new(null, null, false, $"{parameter} is not given.") : await StringAsync(argument.Expression, parameter, cancel);
        }
    }
}
