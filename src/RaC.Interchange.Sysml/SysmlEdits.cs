namespace RaC.Interchange.Sysml;

/// <summary>A replacement of a few characters of a SysML file. Everything else of the file keeps its bytes.</summary>
/// <param name="Span">What is replaced.</param>
/// <param name="Text">What takes its place.</param>
public sealed record SysmlEdit(SourceSpan Span, string Text);

/// <summary>
/// Changes of a system model as edits of its text: only the names that the change concerns are rewritten, so that the
/// comments, the layout and what the reader does not understand stay as their author wrote them.
/// </summary>
public static class SysmlEdits
{
    /// <summary>Whether a text can be written as a name without apostrophes.</summary>
    public static bool IsPlainName(string name) =>
        name.Length > 0 && (char.IsAsciiLetter(name[0]) || name[0] == '_') && name.All(letter => char.IsAsciiLetterOrDigit(letter) || letter == '_') && !Parser.Reserved.Contains(name);

    /// <summary>
    /// Gives an element another name: at its declaration, and at every place of the model that names it. Its persistent
    /// ID does not move.
    /// </summary>
    /// <param name="unrestricted">
    /// Whether any text may be the name, such as the title that a requirements tool gives: a name that is not plain is then
    /// written between apostrophes. Otherwise it must be plain, since code is made from it.
    /// </param>
    /// <exception cref="ArgumentException">The element has no name, belongs to a library, or the new name cannot be written.</exception>
    public static IReadOnlyList<SysmlEdit> Rename(SysmlModel model, SysmlElement element, string name, bool unrestricted = false)
    {
        if (element.Name == null) throw new ArgumentException($"{element} has no name to change.", nameof(element));
        if (element.IsLibrary) throw new ArgumentException($"{element} belongs to a pinned library, which the system cannot change.", nameof(element));
        if (!unrestricted && !IsPlainName(name)) throw new ArgumentException($"'{name}' cannot be a name of SysML: use letters, digits and _, and no keyword.", nameof(name));
        if (name.Length == 0 || name.Any(char.IsControl)) throw new ArgumentException("A name of SysML has at least one character, and no line break.", nameof(name));
        var written = Name(name);
        return [.. model.References.Where(reference => reference.Target == element).Select(reference => reference.Span).Append(element.NameSpan).Distinct()
            .OrderBy(span => span.File, StringComparer.Ordinal).ThenBy(span => span.Start).Select(span => new SysmlEdit(span, written))];
    }

    /// <summary>A name as SysML reads it back: as it is when it is plain, else between apostrophes.</summary>
    public static string Name(string name) => IsPlainName(name) ? name : Quote(name, '\'');

    /// <summary>A text as a SysML string, between quotes, that reads back as the same text.</summary>
    public static string String(string text) => Quote(text, '"');

    private static string Quote(string text, char quote)
    {
        var written = new System.Text.StringBuilder().Append(quote);
        foreach (var letter in text)
            written.Append(letter switch
            {
                '\\' => @"\\", '\n' => @"\n", '\r' => @"\r", '\t' => @"\t",
                _ when letter == quote => $"\\{quote}",
                _ => letter.ToString()
            });
        return written.Append(quote).ToString();
    }

    /// <summary>The width that <see cref="Redoc"/> wraps a doc at, from the start of the line.</summary>
    public const int Width = 120;

    /// <summary>
    /// Gives the doc of an element another text: only what is between /* and */ changes. A text longer than a line is
    /// wrapped at <see cref="Width"/>, and each line after the first begins with a * under the one of /*, so that the
    /// reader joins the lines back into the same text. The edit writes LF line ends: a file that has others gets its own
    /// when the edit is applied to its bytes.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The element has no doc, belongs to a library, or the text cannot be the text of a comment: it holds */, or begins
    /// with a *, which the reader would take for the margin of a line.
    /// </exception>
    public static IReadOnlyList<SysmlEdit> Redoc(SysmlModel model, SysmlElement element, string text)
    {
        if (element.IsLibrary) throw new ArgumentException($"{element} belongs to a pinned library, which the system cannot change.", nameof(element));
        var doc = element.Members.FirstOrDefault(member => member.Keyword == "doc");
        if (doc?.Syntax.TextSpan is not { } span) throw new ArgumentException($"{element} has no doc to change. Write one: doc /* {text} */", nameof(element));
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) throw new ArgumentException($"The doc of {element} cannot be left empty: remove it instead.", nameof(text));
        if (text.Contains("*/", StringComparison.Ordinal) || words[0].StartsWith('*'))
            throw new ArgumentException($"'{text}' cannot be the text of a doc: it holds */, or begins with *.", nameof(text));

        var source = model.Files.First(file => file.Path == span.File).Text;
        var margin = new string(' ', span.Column);
        var lines = new List<System.Text.StringBuilder> { new("/*") };
        var width = span.Column - 1 + 2;
        for (var index = 0; index < words.Length; index++)
        {
            var word = words[index];
            // The last word takes the */ with it. A word stays on its line when the line has none yet, so that a long word is not cut.
            var end = index == words.Length - 1 ? 3 : 0;
            if (width + 1 + word.Length + end > Width && lines[^1].Length > (lines.Count == 1 ? 2 : 1))
            {
                lines.Add(new System.Text.StringBuilder("*"));
                width = span.Column + 1;
            }
            lines[^1].Append(' ').Append(word);
            width += 1 + word.Length;
        }
        lines[^1].Append(" */");
        var written = string.Join("\n" + margin, lines);
        return source.Substring(span.Start, span.Length) == written ? [] : [new(span, written)];
    }

    /// <summary>Gives a value of a metadata usage another text, written as the caller gives it, such as Priority::Must or a string with its quotes.</summary>
    /// <exception cref="ArgumentException">The value belongs to a library.</exception>
    public static IReadOnlyList<SysmlEdit> Revalue(SysmlModel model, SysmlValue value, string text)
    {
        if (model.Files.FirstOrDefault(file => file.Path == value.Span.File) is not { IsLibrary: false }) throw new ArgumentException($"{value.Span} belongs to a pinned library, which the system cannot change.", nameof(value));
        return [new(value.Span, text)];
    }

    /// <summary>
    /// Gives values to the attributes of a metadata of an element: those that a usage of the definition already gives
    /// are changed in place; the others are added to it before its }, or, when the element has none, in a usage of
    /// its own on the line after its first metadata, such as its @Id.
    /// </summary>
    /// <param name="definition">The short name of the definition, as the usage is written, such as Requirement.</param>
    /// <param name="values">By attribute, each written as the caller gives it, such as Priority::Must.</param>
    /// <exception cref="ArgumentException">The element belongs to a library, or the values cannot be placed.</exception>
    public static IReadOnlyList<SysmlEdit> Annotate(SysmlModel model, SysmlElement element, string qualifiedDefinition, string definition, IReadOnlyList<(string Attribute, string Text)> values)
    {
        if (element.IsLibrary) throw new ArgumentException($"{element} belongs to a pinned library, which the system cannot change.", nameof(element));
        var edits = new List<SysmlEdit>();
        var missing = new List<(string Attribute, string Text)>();
        foreach (var (attribute, text) in values)
        {
            if (element.MetadataValue(qualifiedDefinition, attribute) is { } value) edits.AddRange(value.Text == text ? [] : Revalue(model, value, text));
            else missing.Add((attribute, text));
        }
        if (missing.Count == 0) return edits;
        var assignments = string.Join(' ', missing.Select(pair => $"{pair.Attribute} = {pair.Text};"));
        var source = model.Files.First(file => file.Path == element.File).Text;
        if (element.Metadata.FirstOrDefault(usage => usage.Type?.QualifiedName == qualifiedDefinition) is { } existing)
        {
            // @Requirement { kind = Kind::Functional; }: the new values go before the }.
            var end = existing.Span.End - 1;
            if (source[end] != '}') throw new ArgumentException($"The {definition} of {element} has no body to add {string.Join(", ", missing.Select(pair => pair.Attribute))} to.", nameof(element));
            var space = end > 0 && source[end - 1] == ' ' ? "" : " ";
            edits.Add(new(existing.Span with { Start = end, Length = 0 }, $"{space}{assignments} "));
            return edits;
        }
        var after = element.Metadata.FirstOrDefault() ?? throw new ArgumentException($"{element} has no metadata, such as an @Id, after which to add @{definition}.", nameof(element));
        var lineStart = source.LastIndexOf('\n', Math.Max(0, after.Span.Start - 1)) + 1;
        var indentation = source[lineStart..after.Span.Start];
        // On a line of its own only when the metadata before it is: otherwise after it, on its line.
        var separator = indentation.All(letter => letter is ' ' or '\t') ? "\n" + indentation : " ";
        edits.Add(new(after.Span with { Start = after.Span.End, Length = 0 }, $"{separator}@{definition} {{ {assignments} }}"));
        return edits;
    }

    /// <summary>Types a feature by another definition, written as the caller gives it, such as String or ScalarValues::String.</summary>
    /// <exception cref="ArgumentException">The feature is written without a type, or belongs to a library.</exception>
    public static IReadOnlyList<SysmlEdit> Retype(SysmlElement feature, string type)
    {
        if (feature.IsLibrary) throw new ArgumentException($"{feature} belongs to a pinned library, which the system cannot change.", nameof(feature));
        return feature.TypeSpan is { } span ? [new(span, type)] : throw new ArgumentException($"{feature} is written without a type.", nameof(feature));
    }

    /// <summary>
    /// Gives a feature another multiplicity, written as the caller gives it, such as [0..1] or [*]: in place of the one
    /// that it has, or after its type when it is written without one.
    /// </summary>
    /// <exception cref="ArgumentException">The feature is written without a type, or belongs to a library.</exception>
    public static IReadOnlyList<SysmlEdit> Rebound(SysmlElement feature, string multiplicity)
    {
        if (feature.IsLibrary) throw new ArgumentException($"{feature} belongs to a pinned library, which the system cannot change.", nameof(feature));
        if (feature.MultiplicitySpan is { } span) return [new(span, multiplicity)];
        return feature.TypeSpan is { } type ? [new(type with { Start = type.End, Length = 0, Column = type.Column + type.Length }, " " + multiplicity)]
            : throw new ArgumentException($"{feature} is written without a type, after which to write its multiplicity.", nameof(feature));
    }

    /// <summary>
    /// Adds an attribute to a definition, on a line of its own before the } that closes its body, indented as its other
    /// members, with its persistent ID: attribute currency : String { @Id { id = "request-payment-currency"; } }.
    /// </summary>
    /// <param name="type">The type as the caller writes it, such as String or ScalarValues::String.</param>
    /// <param name="multiplicity">Such as [0..1], or null for exactly one.</param>
    /// <exception cref="ArgumentException">The definition belongs to a library, has no body that ends on a line of its own, or the name cannot be written.</exception>
    public static IReadOnlyList<SysmlEdit> AddAttribute(SysmlModel model, SysmlElement definition, string name, string type, string? multiplicity, string id)
    {
        if (definition.IsLibrary) throw new ArgumentException($"{definition} belongs to a pinned library, which the system cannot change.", nameof(definition));
        if (!IsPlainName(name)) throw new ArgumentException($"'{name}' cannot be a name of SysML: use letters, digits and _, and no keyword.", nameof(name));
        var source = model.Files.First(file => file.Path == definition.File).Text;
        var end = definition.Span.End - 1;
        var lineStart = end < 0 ? 0 : source.LastIndexOf('\n', Math.Max(0, end - 1)) + 1;
        if (end < 0 || source[end] != '}' || !source[lineStart..end].All(letter => letter is ' ' or '\t'))
            throw new ArgumentException($"{definition} has no body that ends with a }} on a line of its own, before which to add the attribute {name}.", nameof(definition));
        // The indentation of its last member, or that of the } and four spaces more.
        var indentation = source[lineStart..end] + "    ";
        if (definition.Members.LastOrDefault(member => member.File == definition.File) is { } last)
        {
            var memberLine = source.LastIndexOf('\n', Math.Max(0, last.Span.Start - 1)) + 1;
            if (source[memberLine..last.Span.Start].All(letter => letter is ' ' or '\t')) indentation = source[memberLine..last.Span.Start];
        }
        var text = $"{indentation}attribute {name} : {type}{(multiplicity == null ? "" : " " + multiplicity)} {{ @Id {{ id = {String(id)}; }} }}\n";
        return [new(new SourceSpan(definition.File, lineStart, 0, source.AsSpan(0, lineStart).Count('\n') + 1, 1), text)];
    }

    /// <summary>The text of a file after the edits that concern it. The edits of other files are left out.</summary>
    /// <exception cref="InvalidDataException">Two edits overlap, or an edit is outside the text.</exception>
    public static string Apply(SourceFile file, IEnumerable<SysmlEdit> edits)
    {
        var text = file.Text;
        var end = text.Length;
        // From the last one to the first, so that an edit does not move the place of the next.
        foreach (var edit in edits.Where(edit => edit.Span.File == file.Path).OrderByDescending(edit => edit.Span.Start))
        {
            if (edit.Span.End > end || edit.Span.Start < 0)
                throw new InvalidDataException($"Two edits of {file.Path} overlap at {edit.Span}, or one is outside the text.");
            text = string.Concat(text.AsSpan(0, edit.Span.Start), edit.Text, text.AsSpan(edit.Span.End));
            end = edit.Span.Start;
        }
        return text;
    }
}
