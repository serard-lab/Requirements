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
    public Code Comment(string text) => Code.Escaped(StringLiteral.Blank(text).Replace("*/", "* /").Trim());

    /// <summary>Writes - as _, so AC-MAP-001 gives AC_MAP_001. A reserved word gets a final _.</summary>
    /// <exception cref="ArgumentException">The text is not a plain identifier once converted.</exception>
    public Code Identifier(string text)
    {
        var name = text.Replace('-', '_');
        return !IdentifierPattern().IsMatch(name) ? throw new ArgumentException($"'{text}' cannot be written as a TypeScript identifier.", nameof(text))
            : Code.Escaped(Reserved.Contains(name) ? name + "_" : name);
    }

    /// <summary>
    /// A string literal with the quotes that Prettier chooses: double, unless single ones need fewer escapes. Control
    /// characters, line separators, direction marks and broken pairs are escaped: they would be invisible or invalid in the file.
    /// </summary>
    public Code Literal(string value)
    {
        var quote = value.Count(c => c == '"') > value.Count(c => c == '\'') ? '\'' : '"';
        return Code.Escaped(quote + StringLiteral.Body(value, c => c == quote || c == '\\' ? "\\" + (char)c : c switch
        {
            '\n' => @"\n",
            '\r' => @"\r",
            '\t' => @"\t",
            _ => null
        }, code => code > 0xFFFF ? $@"\u{{{code:x}}}" : $@"\u{code:x4}") + quote);
    }

    [GeneratedRegex(@"\A[A-Za-z_$][A-Za-z0-9_$]*\z")]
    private static partial Regex IdentifierPattern();
}
