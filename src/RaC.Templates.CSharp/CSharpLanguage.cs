using System.Text;
using System.Text.RegularExpressions;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.CSharp;

/// <summary>Writes names and values as C#.</summary>
public sealed partial class CSharpLanguage : ILanguage
{
    public static CSharpLanguage Instance { get; } = new();

    // The keywords, and the contextual keywords that could be read as one. @ is allowed before any name, and keeps it.
    private static readonly HashSet<string> Keywords =
    [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
        "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
        "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long",
        "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
        "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch",
        "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void",
        "volatile", "while",
        "add", "allows", "alias", "and", "ascending", "args", "async", "await", "by", "descending", "dynamic", "equals",
        "extension", "field", "file", "from", "get", "global", "group", "init", "into", "join", "let", "managed", "nameof",
        "nint", "not", "notnull", "nuint", "on", "or", "orderby", "partial", "record", "remove", "required", "scoped", "select",
        "set", "unmanaged", "value", "var", "when", "where", "with", "yield"
    ];

    private CSharpLanguage() { }

    /// <summary>Writes - as _, so AC-MAP-001 gives AC_MAP_001. A keyword gets an @ in front.</summary>
    /// <exception cref="ArgumentException">The text is not a plain identifier once converted.</exception>
    public Code Identifier(string text)
    {
        var name = text.Replace('-', '_');
        return !IdentifierPattern().IsMatch(name) ? throw new ArgumentException($"'{text}' cannot be written as a C# identifier.", nameof(text))
            : Code.Escaped(Keywords.Contains(name) ? "@" + name : name);
    }

    /// <summary>A regular string literal, in double quotes.</summary>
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
            // Control characters, line separators, direction marks and broken pairs would be invisible, or end the
            // literal: C# also reads U+0085, U+2028 and U+2029 as new lines.
            else if (char.IsControl(c) || char.IsSurrogate(c) || Invisible().IsMatch(c.ToString())) result.Append($@"\u{(int)c:x4}");
            else result.Append(c);
        }
        return Code.Escaped(result.Append('"').ToString());
    }

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex IdentifierPattern();

    [GeneratedRegex(@"[\p{Cf}\p{Zl}\p{Zp}]")]
    private static partial Regex Invisible();
}
