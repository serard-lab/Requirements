using System.Text;
using System.Text.RegularExpressions;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.TypeScript;

/// <summary>Writes names and values as TypeScript.</summary>
public sealed partial class TypeScriptLanguage : ILanguage
{
    public static TypeScriptLanguage Instance { get; } = new();

    private static readonly HashSet<string> Reserved =
    [
        "await", "break", "case", "catch", "class", "const", "continue", "debugger", "default", "delete", "do", "else", "enum",
        "export", "extends", "false", "finally", "for", "function", "if", "implements", "import", "in", "instanceof", "interface",
        "let", "new", "null", "package", "private", "protected", "public", "return", "static", "super", "switch", "this", "throw",
        "true", "try", "typeof", "var", "void", "while", "with", "yield"
    ];

    /// <summary>The longest line that Prettier leaves as it is.</summary>
    public const int Width = 80;

    private TypeScriptLanguage() { }

    /// <summary>The text of a comment, on one line. Line feeds and invisible characters become spaces, and nothing can end the comment.</summary>
    public Code Comment(string text) =>
        Code.Escaped(string.Concat(text.Select(c => char.IsControl(c) || Invisible().IsMatch(c.ToString()) ? ' ' : c)).Replace("*/", "* /").Trim());

    /// <summary>Writes - as _, so AC-MAP-001 gives AC_MAP_001. A reserved word gets a final _.</summary>
    /// <exception cref="ArgumentException">The text is not a plain identifier once converted.</exception>
    public Code Identifier(string text)
    {
        var name = text.Replace('-', '_');
        return !IdentifierPattern().IsMatch(name) ? throw new ArgumentException($"'{text}' cannot be written as a TypeScript identifier.", nameof(text))
            : Code.Escaped(Reserved.Contains(name) ? name + "_" : name);
    }

    /// <summary>A string literal with the quotes that Prettier chooses: double, unless single ones need fewer escapes.</summary>
    public Code Literal(string value)
    {
        var quote = value.Count(c => c == '"') > value.Count(c => c == '\'') ? '\'' : '"';
        var result = new StringBuilder().Append(quote);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsSurrogatePair(value, i)) result.Append(c).Append(value[++i]);
            else if (c == quote || c == '\\') result.Append('\\').Append(c);
            else if (c == '\n') result.Append(@"\n");
            else if (c == '\r') result.Append(@"\r");
            else if (c == '\t') result.Append(@"\t");
            // Control characters, line separators, direction marks and broken pairs would be invisible or invalid in the file.
            else if (char.IsControl(c) || char.IsSurrogate(c) || Invisible().IsMatch(c.ToString())) result.Append($@"\u{(int)c:x4}");
            else result.Append(c);
        }
        return Code.Escaped(result.Append(quote).ToString());
    }

    [GeneratedRegex(@"\A[A-Za-z_$][A-Za-z0-9_$]*\z")]
    private static partial Regex IdentifierPattern();

    [GeneratedRegex(@"[\p{Cf}\p{Zl}\p{Zp}]")]
    private static partial Regex Invisible();
}
