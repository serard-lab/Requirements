namespace RaC.Interchange.Sysml;

/// <param name="Upper">Null for any number.</param>
/// <param name="IsDeclared">False when the model gives none, and the element has the default of SysML: exactly one.</param>
public sealed record SysmlMultiplicity(int Lower, int? Upper, bool IsOrdered, bool IsUnique, bool IsDeclared)
{
    public static SysmlMultiplicity One { get; } = new(1, 1, false, true, false);

    public override string ToString() => $"[{(Upper == Lower ? $"{Lower}" : $"{Lower}..{Upper?.ToString() ?? "*"}")}]";
}

/// <summary>A value that a metadata usage gives to an attribute, such as id = "part-orders".</summary>
/// <param name="Text">The value: the content of a string, or the text of a number, of true, of false, of a name or of an expression.</param>
/// <param name="Span">The place of the value: of the string with its quotes, of the number, of the name.</param>
public sealed record SysmlValue(string Name, SysmlValueKind Kind, string Text, SourceSpan Span)
{
    /// <summary>What a reference resolves to, such as the literal Could of Rac::Priority. Null for any other value.</summary>
    public SysmlElement? Target { get; internal set; }
}

/// <summary>
/// The features that a relationship names, from the one that the model resolves first to the one that it means:
/// orders, payment and request for orders.payment.request. The usages before the last one are the path that tells two
/// uses of one definition apart.
/// </summary>
public sealed record SysmlPath(IReadOnlyList<SysmlElement> Steps, SourceSpan Span)
{
    public SysmlElement Last => Steps[^1];

    public override string ToString() => string.Join('.', Steps.Select(step => step.Name));
}

/// <summary>A name in the text and the element that it resolves to: what a rename must change with the declaration.</summary>
public sealed record SysmlReference(SourceSpan Span, SysmlElement Target);

/// <summary>
/// A member of a namespace, resolved: a package, a definition, a usage, a relationship or an import. What it is comes
/// from its <see cref="Keyword"/>, as the text writes it.
/// </summary>
public sealed class SysmlElement
{
    private readonly List<SysmlElement> members = [];

    internal SysmlElement(SyntaxNode syntax, SysmlElement? owner, string file, bool isLibrary)
    {
        Syntax = syntax;
        Owner = owner;
        IsLibrary = isLibrary;
        Keyword = syntax.Keyword;
        Name = syntax.Name?.Text;
        ShortName = syntax.ShortName?.Text;
        Span = syntax.Span;
        NameSpan = syntax.Name?.Span ?? syntax.Span with { Length = Math.Min(syntax.Span.Length, Keyword.Length) };
        QualifiedName = Name == null ? null : owner?.QualifiedName is { } parent ? $"{parent}::{Name}" : owner == null ? Name : null;
        File = file;
    }

    internal SyntaxNode Syntax { get; }

    /// <summary>
    /// What the element is, as SysML writes it: package, part def, part, item def, item, attribute def, attribute,
    /// port def, port, action def, action, enum def, enum, requirement def, requirement, verification def,
    /// verification, metadata def, metadata, subject, objective, ref, flow, allocate, satisfy, verify, import, alias,
    /// doc, or unsupported for a declaration that the reader skipped.
    /// </summary>
    public string Keyword { get; }

    public bool IsDefinition => Keyword.EndsWith(" def", StringComparison.Ordinal);
    public string? Name { get; }
    public string? ShortName { get; }

    /// <summary>The names from the root package, with :: between them. Null for an element without a name, or inside one.</summary>
    public string? QualifiedName { get; }

    public SysmlElement? Owner { get; }
    public IReadOnlyList<SysmlElement> Members => members;
    public string File { get; }
    public SourceSpan Span { get; }

    /// <summary>The place of the name, or of the keyword of an element without a name.</summary>
    public SourceSpan NameSpan { get; }

    /// <summary>Whether a pinned library declares the element, and not the system.</summary>
    public bool IsLibrary { get; }

    public string Visibility => Syntax.Visibility;

    /// <summary>in, out or inout, or null.</summary>
    public string? Direction => Syntax.Direction;

    /// <summary>entry, do or exit for an action that a state performs, or null.</summary>
    public string? Behavior => Syntax.Behavior;

    public bool IsAbstract => Syntax.IsAbstract;
    public bool IsReadOnly => Syntax.IsReadOnly;
    public bool IsDerived => Syntax.IsDerived;

    /// <summary>The persistent ID that a Rac::Id metadata gives, or null.</summary>
    public string? Id { get; internal set; }

    /// <summary>
    /// What identifies the element: its persistent ID, or else its qualified name. An identity made of a name is lost
    /// when the name changes: <see cref="Id"/> tells which one this is.
    /// </summary>
    public string Identity => Id ?? QualifiedName ?? $"{Owner?.Identity}/{Keyword}";

    /// <summary>The text of the doc in the body, or null.</summary>
    public string? Documentation { get; internal set; }

    /// <summary>The definitions after the colon, resolved. One that could not be resolved is left out, and reported.</summary>
    public IReadOnlyList<SysmlElement> Types { get; internal set; } = [];

    public SysmlElement? Type => Types.Count > 0 ? Types[0] : null;

    /// <summary>The place of the name of the first type after the colon, or null when the element is written without a type.</summary>
    public SourceSpan? TypeSpan => Syntax.Types.Count > 0 ? Syntax.Types[0].Span : null;

    /// <summary>Whether the type is written with ~, which reverses the direction of every feature of a port.</summary>
    public bool IsConjugated => Syntax.Types.Any(type => type.IsConjugated);

    /// <summary>What the element specializes or subsets, resolved.</summary>
    public IReadOnlyList<SysmlElement> Specializes { get; internal set; } = [];

    public SysmlMultiplicity Multiplicity { get; internal set; } = SysmlMultiplicity.One;

    /// <summary>The place of the multiplicity with its brackets, or null when the element is written without one.</summary>
    public SourceSpan? MultiplicitySpan => Syntax.Multiplicity?.Span;

    /// <summary>The definition of what a flow carries, or null.</summary>
    public SysmlElement? Payload { get; internal set; }

    /// <summary>Where a flow starts, what an allocation allocates, the requirement that is satisfied or verified, or what an alias or an import names.</summary>
    public SysmlPath? Source { get; internal set; }

    /// <summary>Where a flow ends, what an allocation allocates to, or what satisfies a requirement.</summary>
    public SysmlPath? Target { get; internal set; }

    /// <summary>For an import: whether it brings the members of the namespace (::*), and those of the namespaces inside it (::**).</summary>
    public bool ImportsMembers => Syntax.ImportsMembers;
    public bool ImportsRecursively => Syntax.ImportsRecursively;

    /// <summary>For a metadata usage: the values that it gives.</summary>
    public IReadOnlyList<SysmlValue> Values { get; internal set; } = [];

    /// <summary>For a usage: its value, when the model gives one.</summary>
    public SysmlValue? Value { get; internal set; }

    /// <summary>For an unsupported element: the first words of the declaration that was skipped.</summary>
    public string? Skipped => Keyword == "unsupported" ? Syntax.Text : null;

    /// <summary>The metadata usages in the body.</summary>
    public IEnumerable<SysmlElement> Metadata => members.Where(member => member.Keyword == "metadata");

    /// <summary>The value that a metadata of a definition gives to an attribute, such as Rac::Call and operation, or null.</summary>
    public SysmlValue? MetadataValue(string definition, string attribute) =>
        Metadata.Where(usage => usage.Type?.QualifiedName == definition).SelectMany(usage => usage.Values).FirstOrDefault(value => value.Name == attribute);

    public bool HasMetadata(string definition) => Metadata.Any(usage => usage.Type?.QualifiedName == definition);

    /// <summary>
    /// The features of the element: its own, then those that it inherits from its types and from what it specializes,
    /// nearest first. A feature hides an inherited one of the same name.
    /// </summary>
    public IReadOnlyList<SysmlElement> Features()
    {
        var found = new List<SysmlElement>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<SysmlElement>();
        void Collect(SysmlElement from)
        {
            if (!seen.Add(from)) return;
            foreach (var member in from.members)
                if (member.Name != null && member.Keyword is not ("import" or "alias" or "doc" or "metadata" or "unsupported") && names.Add(member.Name)) found.Add(member);
            foreach (var general in from.Types.Concat(from.Specializes)) Collect(general);
        }
        Collect(this);
        return found;
    }

    /// <summary>Whether the element is the definition, or specializes it, directly or not.</summary>
    public bool ConformsTo(SysmlElement definition)
    {
        var seen = new HashSet<SysmlElement>();
        bool Reaches(SysmlElement from) => from == definition || seen.Add(from) && from.Specializes.Any(Reaches);
        return Reaches(this);
    }

    /// <summary>The element and everything inside it, in the order of the text.</summary>
    public IEnumerable<SysmlElement> Descendants() => members.SelectMany(member => member.Descendants()).Prepend(this);

    internal void Add(SysmlElement member) => members.Add(member);

    public override string ToString() => $"{Keyword} {QualifiedName ?? Name ?? Identity}";
}

/// <summary>The files of a system model, read and resolved together, with everything that is wrong in them.</summary>
public sealed class SysmlModel
{
    internal SysmlModel(IReadOnlyList<SourceFile> files, IReadOnlyList<SysmlElement> roots, IReadOnlyList<SysmlDiagnostic> diagnostics, IReadOnlyList<SysmlReference> references)
    {
        Files = files;
        Roots = roots;
        Diagnostics = diagnostics;
        References = references;
        var ids = new Dictionary<string, SysmlElement>(StringComparer.Ordinal);
        foreach (var element in Elements())
            if (element.Id != null) ids.TryAdd(element.Id, element);
        Ids = ids;
    }

    public IReadOnlyList<SourceFile> Files { get; }

    /// <summary>The root members of the files that were given, without the standard library that the reader holds.</summary>
    public IReadOnlyList<SysmlElement> Roots { get; }

    /// <summary>In the order of the files, then of the text.</summary>
    public IReadOnlyList<SysmlDiagnostic> Diagnostics { get; }

    /// <summary>Every name that was resolved, with what it names.</summary>
    public IReadOnlyList<SysmlReference> References { get; }

    /// <summary>The elements by persistent ID. Of two elements with one ID, which is an error, the first.</summary>
    public IReadOnlyDictionary<string, SysmlElement> Ids { get; }

    public bool HasErrors => Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

    /// <summary>Every element of the files that were given, in the order of the text.</summary>
    public IEnumerable<SysmlElement> Elements() => Roots.SelectMany(root => root.Descendants());

    /// <summary>The element with a qualified name, such as Saga::OrderSystem::orders, or null.</summary>
    public SysmlElement? Find(string qualifiedName) => Elements().FirstOrDefault(element => element.QualifiedName == qualifiedName);
}
