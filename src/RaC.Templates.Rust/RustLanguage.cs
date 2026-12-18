using System.Text;
using System.Text.RegularExpressions;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Rust;

/// <summary>Writes names and values as Rust.</summary>
public sealed partial class RustLanguage : ILanguage
{
    public static RustLanguage Instance { get; } = new();

    /// <summary>The longest line that rustfmt leaves as it is.</summary>
    public const int Width = 100;

    // The strict and reserved keywords of edition 2024. A raw identifier, r#name, keeps the name.
    private static readonly HashSet<string> Keywords =
    [
        "as", "async", "await", "break", "const", "continue", "dyn", "else", "enum", "extern", "false", "fn", "for", "gen",
        "if", "impl", "in", "let", "loop", "match", "mod", "move", "mut", "pub", "ref", "return", "static", "struct", "trait",
        "true", "type", "unsafe", "use", "where", "while",
        "abstract", "become", "box", "do", "final", "macro", "override", "priv", "try", "typeof", "unsized", "virtual", "yield"
    ];

    // Names that cannot be raw identifiers. They get a final _ instead.
    private static readonly HashSet<string> NotRaw = ["crate", "self", "Self", "super", "_"];

    private RustLanguage() { }

    /// <summary>Writes - as _, so AC-MAP-001 gives AC_MAP_001. A keyword becomes a raw identifier, such as r#type.</summary>
    /// <exception cref="ArgumentException">The text is not a plain identifier once converted.</exception>
    public Code Identifier(string text)
    {
        var name = text.Replace('-', '_');
        if (!IdentifierPattern().IsMatch(name)) throw new ArgumentException($"'{text}' cannot be written as a Rust identifier.", nameof(text));
        return Code.Escaped(NotRaw.Contains(name) ? name + "_" : Keywords.Contains(name) ? "r#" + name : name);
    }

    /// <summary>A string literal, in double quotes. Braces stay as they are: only format strings read them.</summary>
    public Code Literal(string value)
    {
        var result = new StringBuilder().Append('"');
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsSurrogatePair(value, i)) result.Append(c).Append(value[++i]);
            else if (c is '"' or '\\') result.Append('\\').Append(c);
            else if (c == '\n') result.Append(@"\n");
            else if (c == '\r') result.Append(@"\r");
            else if (c == '\t') result.Append(@"\t");
            else if (c == '\0') result.Append(@"\0");
            // A lone half of a surrogate pair is not a Unicode scalar value, so Rust cannot hold it: it becomes U+FFFD.
            else if (char.IsSurrogate(c)) result.Append(@"\u{fffd}");
            // Control characters, line separators and direction marks would be invisible in the file.
            else if (char.IsControl(c) || Invisible().IsMatch(c.ToString())) result.Append($@"\u{{{(int)c:x}}}");
            else result.Append(c);
        }
        return Code.Escaped(result.Append('"').ToString());
    }

    /// <summary>The text of a comment that ends with its line. Line feeds and invisible characters become spaces.</summary>
    public Code Comment(string text) => Code.Escaped(string.Concat(text.Select(c => char.IsControl(c) || Invisible().IsMatch(c.ToString()) ? ' ' : c)).Trim());

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex IdentifierPattern();

    [GeneratedRegex(@"[\p{Cf}\p{Zl}\p{Zp}]")]
    private static partial Regex Invisible();
}
