using System.Reflection;
using System.Text.RegularExpressions;

namespace RaC.Interchange.Sysml;

/// <summary>
/// Reads SysML v2 text into a resolved model. SUPPORT.md lists the declarations that it reads. A declaration outside
/// that subset stays in the source and is reported as information, so that reading a file is no claim of conformance.
/// </summary>
public static partial class SysmlReader
{
    /// <summary>Raised whenever the subset, or what the reader resolves in it, changes.</summary>
    public const string Version = "1.3.0";

    /// <summary>The metadata definitions of the Rac library that the reader checks.</summary>
    public const string IdMetadata = "Rac::Id", CallMetadata = "Rac::Call", MessageMetadata = "Rac::Message", RequirementMetadata = "Rac::Requirement";

    /// <summary>Lib/Rac.sysml as RaC ships it. A workspace holds a copy, pinned by its digest, so that every tool reads the same one.</summary>
    public static SourceFile RacLibrary(string path = "models/lib/Rac.sysml") => new(path, Embedded("Rac.sysml"), IsLibrary: true);

    /// <summary>Reads the files together: a name of one resolves in the others. No file is read from disk.</summary>
    public static SysmlModel Read(IEnumerable<SourceFile> files) => new Resolver([.. files]).Read();

    private static string Embedded(string name)
    {
        using var stream = typeof(SysmlReader).Assembly.GetManifestResourceStream($"library/{name}")
            ?? throw new InvalidOperationException($"The resource library/{name} is missing from {typeof(SysmlReader).Assembly.GetName().Name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n");
    }

    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9_-]*(:[A-Za-z0-9][A-Za-z0-9_-]*)*\z")]
    private static partial Regex IdPattern();

    /// <summary>Whether a text can be a persistent ID: words of letters, digits, - and _, with : between them, such as SAGA:REQ-006.</summary>
    public static bool IsId(string text) => IdPattern().IsMatch(text);

    private sealed class Resolver(IReadOnlyList<SourceFile> files)
    {
        private readonly List<SysmlDiagnostic> diagnostics = [];
        private readonly List<SysmlReference> references = [];
        private readonly List<SysmlElement> roots = [];
        private readonly List<SysmlElement> all = [];
        // What was resolved, and what is being resolved: a name that needs its own answer gets none, instead of a loop.
        private readonly HashSet<SysmlElement> headersDone = [], headersBusy = [];
        private readonly Dictionary<SysmlElement, SysmlElement?> targets = [];
        private readonly HashSet<SysmlElement> targetsBusy = [];
        // The elements with a type that was reported as unresolved: what is looked for in them is not reported again.
        private readonly HashSet<SysmlElement> incomplete = [];

        public SysmlModel Read()
        {
            SourceFile[] sources = [new("ScalarValues.sysml", Embedded("ScalarValues.sysml"), IsLibrary: true), .. files];
            foreach (var same in files.GroupBy(file => file.Path).Where(same => same.Count() > 1))
                throw new ArgumentException($"The file {same.Key} is given {same.Count()} times.", nameof(files));
            foreach (var file in sources)
            {
                var problems = new List<SysmlDiagnostic>();
                var nodes = new Parser(new Lexer(file, problems).Read(), problems).ParseFile();
                diagnostics.AddRange(problems);
                foreach (var node in nodes) roots.Add(Create(node, null, file));
            }
            Duplicates(roots, "the model");
            foreach (var element in all) Header(element);
            foreach (var element in all) Body(element);
            foreach (var element in all) Identify(element);
            DuplicateIds();
            foreach (var element in all) Check(element);

            var order = files.Select((file, index) => (file.Path, index)).ToDictionary(pair => pair.Path, pair => pair.index);
            return new(files, [.. roots.Where(root => order.ContainsKey(root.File))],
                [.. diagnostics.Distinct().OrderBy(diagnostic => order.GetValueOrDefault(diagnostic.Span.File, -1)).ThenBy(diagnostic => diagnostic.Span.Start).ThenBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)],
                [.. references.Where(reference => order.ContainsKey(reference.Span.File))]);
        }

        // ---- Elements ----

        private SysmlElement Create(SyntaxNode node, SysmlElement? owner, SourceFile file)
        {
            var element = new SysmlElement(node, owner, file.Path, file.IsLibrary);
            all.Add(element);
            foreach (var member in node.Members) element.Add(Create(member, element, file));
            Duplicates(element.Members, element.QualifiedName ?? element.Keyword);
            element.Documentation = element.Members.FirstOrDefault(member => member.Keyword == "doc")?.Syntax.Text;
            if (node.Keyword == "unsupported")
                Report("sysml-unsupported", DiagnosticSeverity.Information, $"'{node.Text}' is outside the subset that RaC reads. It stays in the source, and nothing is derived from it.", element.NameSpan with { Length = node.Text!.Length });
            if (node.Multiplicity is { } multiplicity)
            {
                if (multiplicity.IsLiteral) element.Multiplicity = new(multiplicity.Lower ?? 0, multiplicity.Upper, node.IsOrdered, !node.IsNonUnique, true);
                else Report("sysml-unsupported", DiagnosticSeverity.Error, "A multiplicity that is an expression is outside the subset that RaC reads. Write its bounds as numbers.", multiplicity.Span);
            }
            if (node.Value is { } value) element.Value = new(element.Name ?? "", value.Kind, value.Text, value.Span);
            // A state performs at most one entry, one do and one exit action, as a state of UML has one of each.
            if (node.Behavior != null && owner?.Keyword != "state")
                Report("sysml-unsupported", DiagnosticSeverity.Error, $"'{node.Behavior} action' is read in a state, not in {(owner == null ? "a file" : An(owner.Keyword))}.", element.NameSpan);
            foreach (var twice in element.Members.Where(member => member.Behavior != null).GroupBy(member => member.Behavior).Where(group => group.Count() > 1))
                Report("sysml-unsupported", DiagnosticSeverity.Error, $"{Shown(element)} has {twice.Count()} {twice.Key} actions: a state performs one. Make one action of their steps.", twice.ElementAt(1).NameSpan);
            return element;
        }

        private void Duplicates(IEnumerable<SysmlElement> members, string where)
        {
            var names = new Dictionary<string, SysmlElement>(StringComparer.Ordinal);
            foreach (var member in members)
                foreach (var name in new[] { member.Name, member.ShortName }.OfType<string>().Distinct())
                    if (!names.TryAdd(name, member) && member.Keyword != "doc")
                        Report("sysml-duplicate-name", DiagnosticSeverity.Error, $"'{name}' is declared twice in {where}: the first time at {names[name].NameSpan}.", member.NameSpan);
        }

        // ---- Types and what is specialized ----

        private void Header(SysmlElement element)
        {
            if (headersDone.Contains(element) || !headersBusy.Add(element)) return;
            var syntax = element.Syntax;
            if (element.Keyword is not ("import" or "alias" or "doc" or "unsupported"))
            {
                // The names after the colon are read where the element is declared; those of a metadata usage, in what it annotates.
                var scope = element.Owner;
                element.Types = [.. syntax.Types.Select(type => Resolve(scope, type)).OfType<SysmlElement>()];
                element.Specializes = [.. syntax.Specializes.Concat(syntax.Redefines).Select(general => Resolve(scope, general)).OfType<SysmlElement>()];
                if (element.Types.Count < syntax.Types.Count || element.Specializes.Count < syntax.Specializes.Count + syntax.Redefines.Count) incomplete.Add(element);
                foreach (var type in element.Types.Where(type => !type.IsDefinition && type.Keyword != "package"))
                    Report("sysml-unresolved", DiagnosticSeverity.Error, $"'{type.Name}' is a {type.Keyword}, not a definition, so it cannot be a type.", syntax.Types[0].Span);
            }
            headersBusy.Remove(element);
            headersDone.Add(element);
        }

        // ---- Names ----

        /// <summary>The element that a qualified name means where it is written. Reports the part that cannot be resolved.</summary>
        private SysmlElement? Resolve(SysmlElement? scope, NameSyntax name)
        {
            SysmlElement? current = null;
            for (var index = 0; index < name.Segments.Count; index++)
            {
                var segment = name.Segments[index];
                var found = index == 0 ? Lexical(scope, segment.Text) : Member(current!, segment.Text, false, []);
                if (found == null)
                {
                    Report("sysml-unresolved", DiagnosticSeverity.Error, index == 0
                        ? $"'{segment.Text}' cannot be resolved{(scope?.QualifiedName is { } where ? $" in {where}" : "")}. Declare it, or import the package that declares it."
                        : $"'{segment.Text}' is not a member of {current!.QualifiedName ?? current.Name}.", segment.Span);
                    return null;
                }
                references.Add(new(segment.Span, found));
                current = found;
            }
            return current;
        }

        /// <summary>The features that a chain means, such as orders, payment and request. Each one after the first is a feature of the one before.</summary>
        private SysmlPath? Resolve(SysmlElement? scope, ChainSyntax chain)
        {
            if (Resolve(scope, chain.Head) is not { } current) return null;
            var steps = new List<SysmlElement> { current };
            foreach (var step in chain.Steps)
            {
                var found = Member(current, step.Text, false, []);
                if (found == null)
                {
                    if (!incomplete.Contains(current))
                        Report("sysml-unresolved", DiagnosticSeverity.Error, $"'{step.Text}' is not a feature of {current.QualifiedName ?? current.Name}" +
                            $"{(current.Type is { } type ? $", which is a {type.QualifiedName}" : "")}.", step.Span);
                    return null;
                }
                references.Add(new(step.Span, found));
                steps.Add(current = found);
            }
            return new(steps, chain.Span);
        }

        // A name is looked for in the namespace where it is written, then in each namespace around it, then among the root packages.
        private SysmlElement? Lexical(SysmlElement? scope, string name)
        {
            for (var space = scope; space != null; space = space.Owner)
                if (Member(space, name, true, []) is { } found) return found;
            return roots.FirstOrDefault(root => root.Name == name || root.ShortName == name);
        }

        /// <summary>The member that a namespace gives a name to: its own, one that it inherits, or one that it imports.</summary>
        /// <param name="inside">Whether the name is written inside the namespace, where its private members and imports count too.</param>
        private SysmlElement? Member(SysmlElement space, string name, bool inside, HashSet<SysmlElement> visiting)
        {
            if (!visiting.Add(space)) return null;
            foreach (var member in space.Members)
                if ((member.Name == name || member.ShortName == name) && member.Keyword != "doc" && (inside || member.Visibility == "public"))
                    return member.Keyword == "alias" ? Aimed(member) : member;
            Header(space);
            foreach (var general in space.Types.Concat(space.Specializes))
                if (Member(general, name, false, visiting) is { } inherited) return inherited;
            foreach (var import in space.Members.Where(member => member.Keyword == "import" && (inside || member.Visibility == "public")))
            {
                if (Aimed(import) is not { } target) continue;
                if (!import.ImportsMembers && (target.Name == name || target.ShortName == name)) return target;
                if (import.ImportsMembers && Member(target, name, false, visiting) is { } imported) return imported;
                if (import.ImportsRecursively && Nested(target, name, visiting) is { } nested) return nested;
            }
            return null;
        }

        private SysmlElement? Nested(SysmlElement space, string name, HashSet<SysmlElement> visiting)
        {
            foreach (var member in space.Members.Where(member => member.Visibility == "public" && member.Members.Count > 0))
                if ((Member(member, name, false, visiting) ?? Nested(member, name, visiting)) is { } found) return found;
            return null;
        }

        // What an import or an alias names. While it is being resolved it names nothing, so that it cannot answer for itself.
        private SysmlElement? Aimed(SysmlElement element)
        {
            if (targets.TryGetValue(element, out var known)) return known;
            if (!targetsBusy.Add(element)) return null;
            var target = element.Syntax.From is { } from ? Resolve(element.Owner, from.Head) : null;
            targetsBusy.Remove(element);
            return targets[element] = target;
        }

        // ---- Relationships and values ----

        // A state of the state definition that holds a transition or an entry.
        private SysmlPath? State(SysmlElement element, ChainSyntax chain)
        {
            var path = Resolve(element.Owner, chain);
            if (path?.Last is { Keyword: not "state" } other)
            {
                Report("sysml-unresolved", DiagnosticSeverity.Error, $"'{other.Name}' is a {other.Keyword}, not a state.", chain.Span);
                return null;
            }
            return path;
        }

        private void Body(SysmlElement element)
        {
            var syntax = element.Syntax;
            switch (element.Keyword)
            {
                case "import" or "alias":
                    if (Aimed(element) is { } target) element.Source = new([target], syntax.From!.Span);
                    break;
                case "flow" or "message":
                    element.Payload = syntax.Payload == null ? null : Resolve(element.Owner, syntax.Payload);
                    element.Source = Resolve(element.Owner, syntax.From!);
                    element.Target = Resolve(element.Owner, syntax.To!);
                    break;
                case "transition":
                    element.Payload = syntax.Payload == null ? null : Resolve(element.Owner, syntax.Payload);
                    element.Source = State(element, syntax.From!);
                    element.Target = State(element, syntax.To!);
                    if (syntax.Value is { } guard) element.Value = new(syntax.Accepted?.Text ?? "", guard.Kind, guard.Text, guard.Span);
                    break;
                case "entry":
                    element.Target = State(element, syntax.To!);
                    break;
                case "succession":
                    element.Source = Resolve(element.Owner, syntax.From!);
                    element.Target = Resolve(element.Owner, syntax.To!);
                    // The messages of a scenario, or the actions of the action, or action definition, that holds the succession.
                    bool Ordered(SysmlElement end) => end.Keyword == "message" || end.Keyword == "action" && end.Owner == element.Owner && element.Owner?.Keyword is "action" or "action def";
                    const string orders = "a succession orders the messages of a scenario, or the actions of the action that holds it";
                    if (element.Source?.Last is { } first && !Ordered(first)) Report("sysml-unresolved", DiagnosticSeverity.Error, $"'{first.Name}' is {An(first.Keyword)}{(first.Keyword == "action" ? " of another element" : "")}: {orders}.", syntax.From!.Span);
                    else if (element.Target?.Last is { } next && !Ordered(next)) Report("sysml-unresolved", DiagnosticSeverity.Error, $"'{next.Name}' is {An(next.Keyword)}{(next.Keyword == "action" ? " of another element" : "")}: {orders}.", syntax.To!.Span);
                    break;
                case "allocate" or "satisfy":
                    element.Source = Resolve(element.Owner, syntax.From!);
                    element.Target = Resolve(element.Owner, syntax.To!);
                    break;
                case "verify":
                    element.Source = Resolve(element.Owner, syntax.From!);
                    break;
                case "metadata":
                    var definition = element.Type;
                    if (definition != null && definition.Keyword != "metadata def")
                        Report("sysml-unresolved", DiagnosticSeverity.Error, $"'{definition.Name}' is a {definition.Keyword}, not a metadata definition.", syntax.Types[0].Span);
                    // A name given as a value is read where the metadata is written: in the element that it annotates.
                    element.Values = [.. syntax.Values.Select(value => new SysmlValue(value.Name.Text, value.Value.Kind, value.Value.Text, value.Value.Span)
                    {
                        Target = value.Value.Name is { } name ? Resolve(element.Owner, name) : null
                    })];
                    if (definition?.Keyword == "metadata def")
                        foreach (var (name, _) in syntax.Values)
                        {
                            if (Member(definition, name.Text, false, []) is { } attribute) references.Add(new(name.Span, attribute));
                            else Report("sysml-unresolved", DiagnosticSeverity.Error, $"'{name.Text}' is not an attribute of {definition.QualifiedName}.", name.Span);
                        }
                    break;
            }
        }

        // ---- Persistent IDs and the metadata of RaC ----

        private void Identify(SysmlElement element)
        {
            var given = element.Metadata.Where(usage => usage.Type?.QualifiedName == IdMetadata).ToArray();
            if (given.Length == 0) return;
            if (given.Length > 1) Report("sysml-duplicate-id", DiagnosticSeverity.Error, $"{Shown(element)} has {given.Length} persistent IDs. Keep one.", given[1].NameSpan);
            if (String(given[0], "id") is not { } id) return;
            if (IsId(id.Text)) element.Id = id.Text;
            else Report("sysml-invalid-id", DiagnosticSeverity.Error,
                $"'{id.Text}' cannot be a persistent ID. Use words of letters, digits, - and _, with : between them, such as part-orders or SAGA:REQ-006.", id.Span);
        }

        private void DuplicateIds()
        {
            foreach (var same in all.Where(element => element.Id != null).GroupBy(element => element.Id!, StringComparer.Ordinal))
                foreach (var later in same.Skip(1))
                {
                    var id = later.Metadata.First(usage => usage.Type?.QualifiedName == IdMetadata).Values.First(value => value.Name == "id");
                    Report("sysml-duplicate-id", DiagnosticSeverity.Error, $"The persistent ID '{same.Key}' is already bound to {Shown(same.First())}, at {same.First().NameSpan}. Two elements cannot share one.", id.Span);
                    later.Id = null;
                }
        }

        private void Check(SysmlElement element)
        {
            foreach (var usage in element.Metadata)
                switch (usage.Type?.QualifiedName)
                {
                    case CallMetadata or MessageMetadata when element.Keyword != "action":
                        Report("sysml-metadata", DiagnosticSeverity.Error, $"{usage.Type.QualifiedName} annotates an action usage, not a {element.Keyword}.", usage.NameSpan);
                        break;
                    case CallMetadata:
                        if (usage.Values.Any(value => value.Name == "operation")) String(usage, "operation");
                        break;
                    case MessageMetadata:
                        String(usage, "flowId");
                        break;
                    case RequirementMetadata when element.Keyword != "requirement":
                        Report("sysml-metadata", DiagnosticSeverity.Error, $"{RequirementMetadata} annotates a requirement usage, not a {element.Keyword}.", usage.NameSpan);
                        break;
                    case RequirementMetadata:
                        Classification(usage);
                        break;
                }
        }

        // Each value of Rac::Requirement is a literal of the enumeration that types its attribute, or a string.
        private void Classification(SysmlElement usage)
        {
            foreach (var value in usage.Values)
            {
                if (Member(usage.Type!, value.Name, false, []) is not { } attribute) continue;
                if (attribute.Type is { Keyword: "enum def" } enumeration)
                {
                    if (value.Kind == SysmlValueKind.Reference && value.Target == null) continue;
                    if (value.Target is not { Keyword: "enum" } literal || literal.Owner != enumeration)
                        Report("sysml-metadata", DiagnosticSeverity.Error, $"{value.Name} of {RequirementMetadata} is a literal of {enumeration.QualifiedName}, such as " +
                            $"{enumeration.Name}::{enumeration.Members.FirstOrDefault(member => member.Keyword == "enum")?.Name};", value.Span);
                }
                else if (value.Kind != SysmlValueKind.String)
                    Report("sysml-metadata", DiagnosticSeverity.Error, $"{value.Name} of {RequirementMetadata} is a string, written between quotes.", value.Span);
            }
        }

        // The value of an attribute that a metadata of RaC must give as a string.
        private SysmlValue? String(SysmlElement usage, string attribute)
        {
            var value = usage.Values.FirstOrDefault(value => value.Name == attribute);
            if (value == null) Report("sysml-metadata", DiagnosticSeverity.Error, $"{usage.Type!.QualifiedName} needs a value for {attribute}, such as {attribute} = \"...\";", usage.NameSpan);
            else if (value.Kind != SysmlValueKind.String) Report("sysml-metadata", DiagnosticSeverity.Error, $"{attribute} of {usage.Type!.QualifiedName} is a string, written between quotes.", value.Span);
            else return value;
            return null;
        }

        // A keyword with its article: an action, a message.
        private static string An(string keyword) => ("aeiou".Contains(keyword[0]) ? "an " : "a ") + keyword;

        private static string Shown(SysmlElement element) => element.QualifiedName ?? $"a {element.Keyword} of {element.Owner?.QualifiedName ?? "the model"}";

        private void Report(string code, DiagnosticSeverity severity, string message, SourceSpan span) => diagnostics.Add(new(code, severity, message, span));
    }
}
