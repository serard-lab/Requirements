using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Rename;
using Microsoft.CodeAnalysis.Text;
using RaC.Graph;
using RaC.Ids;

namespace RaC.Frontend.Edits;

/// <summary>A relation that a class declares with a marker interface, and the kinds of concepts it may join.</summary>
public sealed record EditRule(string Relation, string Marker, IReadOnlyList<string> From, IReadOnlyList<string> To);

public static class EditRules
{
    public static IReadOnlyList<EditRule> All { get; } =
    [
        new("satisfies", "ISatisfies", ["feature", "artefact"], ["requirement"]),
        new("verifies", "IVerifies", ["criterion", "artefact"], ["requirement"]),
        new("refines", "IRefines", ["requirement"], ["requirement"]),
        new("derivedFrom", "IDerivedFrom", ["requirement"], ["requirement"]),
        new("requires", "IRequires", ["feature"], ["feature"]),
        new("addresses", "IAddresses", ["requirement"], ["risk"]),
        new("controlledBy", "IControlledBy", ["feature"], ["toggle"]),
        new("whenEnabled", "IWhenEnabled", ["criterion"], ["toggle"]),
        new("whenDisabled", "IWhenDisabled", ["criterion"], ["toggle"])
    ];

    public static EditRule? Of(string? relation) => All.FirstOrDefault(rule => rule.Relation == relation);
}

/// <summary>
/// One diagram operation. addRelation and removeRelation use From, Relation and To; moveRelation uses Before and After;
/// newConcept uses Spec, Kind, Name and Text; rename and removeConcept use Id and Name.
/// </summary>
public sealed record EditOperation(string Operation, string? From = null, string? Relation = null, string? To = null,
    Edge? Before = null, Edge? After = null, string? Spec = null, string? Kind = null, string? Name = null, string? Text = null,
    string? Id = null)
{
    public Edge Edge => new(From ?? "", Relation ?? "", To ?? "");

    public static EditOperation Add(Edge edge) => new("addRelation", edge.From, edge.Relation, edge.To);
    public static EditOperation Remove(Edge edge) => new("removeRelation", edge.From, edge.Relation, edge.To);
}

/// <summary>How a rename changes a stable ID.</summary>
public sealed record IdChange(string From, string To);

/// <param name="Solution">The solution after the edit, or null when the edit is refused.</param>
/// <param name="Inverse">The operation that undoes this one.</param>
/// <param name="Id">The ID of the concept that the operation created or renamed.</param>
/// <param name="Ids">The stable IDs that a rename changes: the diagram asks for confirmation when there is one.</param>
public sealed record EditResult(Solution? Solution, string? Refusal = null, EditOperation? Inverse = null, string? Id = null,
    IReadOnlyList<IdChange>? Ids = null)
{
    public static EditResult Refuse(string reason) => new(null, reason);
}

/// <summary>
/// The edits that a diagram asks for, computed on the syntax trees and symbols of a read: free of any editor protocol,
/// so that rac lsp, an analyzer or another tool can call them. Each returns a new solution and never writes a file.
/// Relation edits change only the base list they touch, so that adding then removing a relation gives back the same bytes.
/// </summary>
public static class ConceptEdits
{
    private static readonly Regex Words = new("(?<=[a-z0-9])(?=[A-Z])", RegexOptions.Compiled);

    /// <param name="solution">The solution that the model was read from.</param>
    public static async Task<EditResult> ApplyAsync(Solution solution, StaticModel model, EditOperation operation, CancellationToken cancel = default)
    {
        switch (operation.Operation)
        {
            case "addRelation":
            case "removeRelation":
            {
                var present = operation.Operation == "addRelation";
                var change = await RelationAsync(solution, model, operation.Edge, present, cancel);
                return change.Refusal != null ? EditResult.Refuse(change.Refusal)
                    : new(Apply(solution, [change.Change!.Value]), Inverse: present ? EditOperation.Remove(operation.Edge) : EditOperation.Add(operation.Edge));
            }
            case "moveRelation":
                return await MoveAsync(solution, model, operation, cancel);
            case "newConcept":
                return await NewConceptAsync(solution, model, operation, cancel);
            case "rename":
                return await RenameAsync(solution, model, operation.Id ?? "", operation.Name ?? "", cancel);
            case "removeConcept":
                // Only the exact text that newConcept inserted is taken back, by whoever kept it.
                return EditResult.Refuse("The file changed since this concept was created: delete it in the source.");
            default:
                return EditResult.Refuse($"Unknown operation {operation.Operation}.");
        }
    }

    // A change to one document, against the text of the solution that the model was read from.
    private readonly record struct Change(DocumentId Document, TextChange Text);

    private sealed record Located(Change? Change, string? Refusal, TypeDeclarationSyntax? Owner = null, BaseTypeSyntax? Entry = null);

    private static Node? NodeOf(StaticModel model, string id) => model.Graph.Nodes.FirstOrDefault(n => n.Id == id);

    private static string? Allows(StaticModel model, Edge edge)
    {
        var rule = EditRules.Of(edge.Relation);
        var from = NodeOf(model, edge.From);
        var to = NodeOf(model, edge.To);
        if (rule == null) return $"The relation {edge.Relation} is derived from the code and cannot be edited here.";
        if (from == null || to == null) return "This relation joins a concept that is no longer in the sources.";
        if (!rule.From.Contains(from.Kind) || !rule.To.Contains(to.Kind))
            return $"A {from.Kind} cannot declare {edge.Relation} towards a {to.Kind}.";
        return null;
    }

    /// <summary>The class whose base list declares a concept's relations: the criterion class tagged with a criterion's ID, otherwise the concept's own class.</summary>
    public static INamedTypeSymbol? Owner(StaticModel model, string id)
    {
        if (NodeOf(model, id) is not { } node) return null;
        if (node.Kind == "criterion")
            return model.Graph.In(id).Where(e => e.Relation == "checks")
                .Select(e => model.Declarations.GetValueOrDefault(e.From)).OfType<INamedTypeSymbol>().FirstOrDefault();
        return model.Declarations.GetValueOrDefault(id) as INamedTypeSymbol;
    }

    private static IEnumerable<TypeDeclarationSyntax> Declarations(Solution solution, INamedTypeSymbol type, CancellationToken cancel) =>
        type.DeclaringSyntaxReferences.Select(r => r.GetSyntax(cancel)).OfType<TypeDeclarationSyntax>()
            .Where(d => solution.GetDocumentId(d.SyntaxTree) != null);

    private static async Task<Located> RelationAsync(Solution solution, StaticModel model, Edge edge, bool present, CancellationToken cancel)
    {
        if (Allows(model, edge) is { } refusal) return new(null, refusal);
        var known = model.Graph.Out(edge.From).Contains(edge);
        if (known == present) return new(null, present ? "This relation is already declared." : "This relation is not declared.");
        var rule = EditRules.Of(edge.Relation)!;
        var owner = Owner(model, edge.From);
        var from = model.Graph[edge.From];
        if (owner == null) return new(null, $"No class in the sources declares the relations of {from.Name}.");
        var target = model.Declarations.GetValueOrDefault(edge.To) as INamedTypeSymbol;
        if (target == null) return new(null, $"{model.Graph[edge.To].Name} has no declaration in the sources.");
        var parts = Declarations(solution, owner, cancel).ToList();
        if (parts.Count == 0) return new(null, $"{owner.Name} is not declared in the sources of the workspace.");
        return present ? await AddAsync(solution, parts, rule, target, cancel) : await RemoveAsync(solution, parts, rule, target, cancel);
    }

    // The marker interface over the target, spelled as the declaration's file would spell it.
    private static async Task<string?> MarkerAsync(Solution solution, TypeDeclarationSyntax declaration, EditRule rule, INamedTypeSymbol target, CancellationToken cancel)
    {
        var document = solution.GetDocument(declaration.SyntaxTree)!;
        var semantic = (await document.GetSemanticModelAsync(cancel))!;
        var marker = semantic.Compilation.GetTypeByMetadataName($"RaC.Sdk.{rule.Marker}`1");
        var local = SymbolFinder.FindSimilarSymbols(target, semantic.Compilation, cancel).FirstOrDefault();
        return marker == null || local == null ? null : marker.Construct(local).ToMinimalDisplayString(semantic, declaration.SpanStart);
    }

    private static async Task<Located> AddAsync(Solution solution, List<TypeDeclarationSyntax> parts, EditRule rule, INamedTypeSymbol target, CancellationToken cancel)
    {
        // Among partial declarations, the one that already has a base list.
        var declaration = parts.FirstOrDefault(p => p.BaseList != null) ?? parts[0];
        var entry = await MarkerAsync(solution, declaration, rule, target, cancel);
        if (entry == null) return new(null, $"The project of {declaration.Identifier.ValueText} does not see {rule.Marker} or {target.Name}.");
        var id = solution.GetDocumentId(declaration.SyntaxTree)!;
        var text = await declaration.SyntaxTree.GetTextAsync(cancel);
        if (declaration.BaseList is not { } list)
            return new(new Change(id, new TextChange(new TextSpan(Head(declaration).Span.End, 0), " : " + entry)), null, declaration);
        var last = list.Types.Last();
        var lines = text.Lines;
        // One entry per line stays one entry per line, at the indentation of the last one.
        var multiline = lines.GetLineFromPosition(list.Types.First().SpanStart).LineNumber != lines.GetLineFromPosition(last.SpanStart).LineNumber;
        string separator;
        if (multiline)
        {
            var line = lines.GetLineFromPosition(last.SpanStart);
            var indent = text.ToString(TextSpan.FromBounds(line.Start, last.SpanStart));
            separator = "," + EndOfLine(text) + (indent.Trim().Length == 0 ? indent : new string(' ', indent.Length));
        }
        else separator = ", ";
        return new(new Change(id, new TextChange(new TextSpan(last.Span.End, 0), separator + entry)), null, declaration);
    }

    private static async Task<Located> RemoveAsync(Solution solution, List<TypeDeclarationSyntax> parts, EditRule rule, INamedTypeSymbol target, CancellationToken cancel)
    {
        var key = SymbolKeys.Key(target.OriginalDefinition);
        foreach (var declaration in parts)
        {
            if (declaration.BaseList is not { } list) continue;
            var semantic = (await solution.GetDocument(declaration.SyntaxTree)!.GetSemanticModelAsync(cancel))!;
            var entries = list.Types;
            for (var i = 0; i < entries.Count; i++)
            {
                // Whatever its spelling: an alias, a qualified name or a global using.
                if (semantic.GetTypeInfo(entries[i].Type, cancel).Type is not INamedTypeSymbol { TypeArguments.Length: 1 } type ||
                    !SymbolKeys.IsSdk(type.OriginalDefinition, $"RaC.Sdk.{rule.Marker}`1") ||
                    SymbolKeys.Key(type.TypeArguments[0].OriginalDefinition) != key)
                    continue;
                var span = entries.Count == 1 ? TextSpan.FromBounds(list.ColonToken.GetPreviousToken().Span.End, entries[0].Span.End)
                    : i > 0 ? TextSpan.FromBounds(entries[i - 1].Span.End, entries[i].Span.End)
                    : TextSpan.FromBounds(entries[0].SpanStart, entries[1].SpanStart);
                return new(new Change(solution.GetDocumentId(declaration.SyntaxTree)!, new TextChange(span, "")), null, declaration, entries[i]);
            }
        }
        return new(null, $"This relation is not declared with {rule.Marker}<{target.Name}> in the base list of {parts[0].Identifier.ValueText}: " +
            "it comes from a base type, so edit it in the source.");
    }

    // The end of a declaration's head: its name, type parameters and primary constructor.
    private static SyntaxNodeOrToken Head(TypeDeclarationSyntax declaration) =>
        declaration.ParameterList ?? (SyntaxNodeOrToken?)declaration.TypeParameterList ?? declaration.Identifier;

    private static string EndOfLine(SourceText text) => text.ToString().Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

    private static async Task<EditResult> MoveAsync(Solution solution, StaticModel model, EditOperation operation, CancellationToken cancel)
    {
        if (operation.Before is not { } before || operation.After is not { } after) return EditResult.Refuse("A move needs the relation before and after.");
        if (Allows(model, after) is { } refusal) return EditResult.Refuse(refusal);
        var removed = await RelationAsync(solution, model, before, false, cancel);
        if (removed.Refusal != null) return EditResult.Refuse(removed.Refusal);
        if (model.Graph.Out(after.From).Contains(after)) return EditResult.Refuse("This relation is already declared.");
        var inverse = new EditOperation("moveRelation", Before: after, After: before);
        var owner = Owner(model, after.From);
        // On the same class, the entry is rewritten in place.
        if (owner != null && SymbolEqualityComparer.Default.Equals(owner, Owner(model, before.From)))
        {
            var target = model.Declarations.GetValueOrDefault(after.To) as INamedTypeSymbol;
            var entry = target == null ? null : await MarkerAsync(solution, removed.Owner!, EditRules.Of(after.Relation)!, target, cancel);
            if (entry == null) return EditResult.Refuse($"The project of {owner.Name} does not see {after.Relation}'s marker or its target.");
            var change = new Change(removed.Change!.Value.Document, new TextChange(removed.Entry!.Span, entry));
            return new(Apply(solution, [change]), Inverse: inverse);
        }
        var added = await RelationAsync(solution, model, after, true, cancel);
        if (added.Refusal != null) return EditResult.Refuse(added.Refusal);
        return new(Apply(solution, [removed.Change!.Value, added.Change!.Value]), Inverse: inverse);
    }

    private static Solution Apply(Solution solution, IEnumerable<Change> changes)
    {
        foreach (var group in changes.GroupBy(c => c.Document))
        {
            var text = solution.GetDocument(group.Key)!.GetTextAsync().Result;
            solution = solution.WithDocumentText(group.Key, text.WithChanges(group.Select(c => c.Text).OrderBy(c => c.Span.Start)));
        }
        return solution;
    }

    private static async Task<EditResult> NewConceptAsync(Solution solution, StaticModel model, EditOperation operation, CancellationToken cancel)
    {
        var (spec, kind, name) = (operation.Spec ?? "", operation.Kind ?? "", operation.Name ?? "");
        if (kind is not ("requirement" or "feature")) return EditResult.Refuse($"A {kind} cannot be created from the diagram. Declare it in the source.");
        if (model.Declarations.GetValueOrDefault(spec) is not INamedTypeSymbol root) return EditResult.Refuse("This specification has no declaration in the sources.");
        if (!SyntaxFacts.IsValidIdentifier(name) || SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None) return EditResult.Refuse("A name must be a C# identifier.");
        if (root.ContainingNamespace.GetTypeMembers(name).Length > 0) return EditResult.Refuse($"{name} is already declared in {root.ContainingNamespace.ToDisplayString()}.");
        string id;
        try { id = $"{spec}:{RacIdRule.Format(name, kind == "requirement" ? RacIdKind.Requirement : RacIdKind.Other)}"; }
        catch (ArgumentException error) { return EditResult.Refuse(error.Message.Split(" (Parameter")[0]); }
        if (NodeOf(model, id) != null) return EditResult.Refuse($"The ID {id} is already used.");

        // After the last sibling of the same kind, or after the specification itself.
        var siblings = model.Graph.Out(spec).Where(e => e.Relation == "contains" && model.Graph[e.To].Kind == kind)
            .Select(e => model.Declarations.GetValueOrDefault(e.To) as INamedTypeSymbol).OfType<INamedTypeSymbol>()
            .SelectMany(type => Declarations(solution, type, cancel)).ToList();
        var anchor = siblings.Count > 0 ? siblings.GroupBy(d => d.SyntaxTree.FilePath).First().Last()
            : Declarations(solution, root, cancel).FirstOrDefault();
        if (anchor == null) return EditResult.Refuse("The specification is not declared in the sources of the workspace.");
        var text = await anchor.SyntaxTree.GetTextAsync(cancel);
        var eol = EndOfLine(text);
        var line = text.Lines.GetLineFromPosition(anchor.SpanStart);
        var indent = text.ToString(TextSpan.FromBounds(line.Start, anchor.SpanStart));
        if (indent.Trim().Length > 0) indent = "";
        var quoted = SymbolDisplay.FormatLiteral(Regex.Replace(operation.Text ?? "", @"[\r\n]+", " "), quote: true);
        string[] body = kind == "requirement"
            ? [$"public sealed class {name} : FunctionalRequirement", "{", $"    public override string Statement => {quoted};", "",
               "    public override Intent Intent => new(Why: \"State why this requirement exists.\");", "}"]
            : [$"public sealed class {name} : Feature", "{", $"    public override string Title => {quoted};", "}"];
        var inserted = eol + string.Concat(body.Select(l => eol + (l.Length == 0 ? "" : indent + l)));
        var change = new Change(solution.GetDocumentId(anchor.SyntaxTree)!, new TextChange(new TextSpan(anchor.Span.End, 0), inserted));
        return new(Apply(solution, [change]), Inverse: new("removeConcept", Id: id, Name: name), Id: id);
    }

    private static async Task<EditResult> RenameAsync(Solution solution, StaticModel model, string id, string name, CancellationToken cancel)
    {
        if (NodeOf(model, id) is not { } node || model.Declarations.GetValueOrDefault(id) is not { } symbol)
            return EditResult.Refuse("This concept has no declaration to rename.");
        if (!SyntaxFacts.IsValidIdentifier(name) || SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None) return EditResult.Refuse("A name must be a C# identifier.");
        if (name == symbol.Name) return new(solution);
        if (!symbol.Locations.Any(l => l.IsInSource && solution.GetDocumentId(l.SourceTree) != null))
            return EditResult.Refuse($"{symbol.Name} is declared outside the sources of the workspace, such as in a package.");
        var container = (INamespaceOrTypeSymbol?)symbol.ContainingType ?? symbol.ContainingNamespace;
        if (container.GetMembers(name).Any(m => !SymbolEqualityComparer.Default.Equals(m, symbol)))
            return EditResult.Refuse($"{name} already exists in {container.ToDisplayString()}.");
        IReadOnlyList<IdChange> ids;
        try { ids = IdsAfterRename(model, node, symbol, name); }
        catch (ArgumentException error) { return EditResult.Refuse($"{name} gives no valid ID: {error.Message.Split(" (Parameter")[0]}"); }
        var renamed = await Renamer.RenameSymbolAsync(solution, symbol, new SymbolRenameOptions(), name, cancel);
        // A file named after the type follows it, as in the C# editor. Others keep their name.
        if (symbol is INamedTypeSymbol)
            foreach (var location in symbol.Locations.Where(l => l.IsInSource))
                if (solution.GetDocumentId(location.SourceTree) is { } document && renamed.GetDocument(document) is { FilePath: { } path } kept &&
                    kept.Name == symbol.Name + ".cs")
                    renamed = renamed.WithDocumentName(document, name + ".cs").WithDocumentFilePath(document, Path.Combine(Path.GetDirectoryName(path)!, name + ".cs"));
        var newId = ids.FirstOrDefault(c => c.From == id)?.To ?? id;
        return new(renamed, Inverse: new("rename", Id: newId, Name: symbol.Name), Id: newId, Ids: ids);
    }

    /// <summary>The stable IDs that renaming a concept's symbol changes, by the same rule as the reader.</summary>
    public static IReadOnlyList<IdChange> IdsAfterRename(StaticModel model, Node node, ISymbol symbol, string name)
    {
        var changes = new List<IdChange>();
        var spec = node.Id.Split(':')[0];
        void Map(string from, string to)
        {
            if (from != to && changes.All(c => c.From != from)) changes.Add(new(from, to));
        }
        void Prefix(string from, string to, char separator)
        {
            foreach (var other in model.Graph.Nodes)
                if (other.Id == from || other.Id.StartsWith(from + separator, StringComparison.Ordinal)) Map(other.Id, to + other.Id[from.Length..]);
        }
        string Kebab(string text) => Words.Replace(text, "-").ToUpperInvariant();
        switch (node.Kind)
        {
            case "spec":
                Prefix(node.Id, RacIdRule.Format(name, RacIdKind.Specification), ':');
                break;
            case "requirement":
                Map(node.Id, $"{spec}:{RacIdRule.Format(name, RacIdKind.Requirement)}");
                break;
            case "criterion":
                var local = RacIdRule.Format(name, RacIdKind.Criterion);
                Map(node.Id, $"{spec}:{local}");
                Map($"{spec}:TEST:{node.Id[(spec.Length + 1)..]}", $"{spec}:TEST:{local}");
                break;
            case "feature" or "risk" or "artefact" or "precondition":
                Map(node.Id, $"{spec}:{RacIdRule.Format(name, RacIdKind.Other)}");
                break;
            case "toggle":
                Map(node.Id, $"{spec}:TOGGLE:{name}");
                break;
            case "context":
                Prefix(node.Id, $"{spec}:CONTEXT:{name}", '.');
                break;
            case "property":
                Map(node.Id, node.Id[..(node.Id.LastIndexOf('.') + 1)] + name);
                break;
            case "operation" when node.Id == $"{spec}:OP-{Kebab(symbol.Name)}":
                // An operation that .Named(...) does not name is named after its method.
                Map(node.Id, $"{spec}:OP-{Kebab(name)}");
                break;
            case "test" when symbol is IMethodSymbol && node.Id.EndsWith("." + symbol.Name, StringComparison.Ordinal):
                Map(node.Id, node.Id[..^symbol.Name.Length] + name);
                break;
        }
        // Test methods are named after the full name of their class.
        if (symbol is INamedTypeSymbol type)
        {
            var full = SymbolKeys.FullName(type);
            var after = full[..^type.MetadataName.Length] + name + (type.Arity > 0 ? "`" + type.Arity : "");
            foreach (var (id, declared) in model.Declarations)
                if (declared is IMethodSymbol method && model.Graph[id].Kind == "test" && id.Contains($":{full}.", StringComparison.Ordinal) &&
                    SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, type.OriginalDefinition))
                    Map(id, id.Replace($":{full}.", $":{after}.", StringComparison.Ordinal));
        }
        return changes;
    }
}
