using System.Text.RegularExpressions;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Python;

/// <summary>Writes names and values as Python.</summary>
public sealed partial class PythonLanguage : ILanguage
{
    public static PythonLanguage Instance { get; } = new();

    // The keywords, and the soft keywords, which are names only in some places.
    private static readonly HashSet<string> Reserved =
    [
        "False", "None", "True", "and", "as", "assert", "async", "await", "break", "class", "continue", "def", "del", "elif",
        "else", "except", "finally", "for", "from", "global", "if", "import", "in", "is", "lambda", "nonlocal", "not", "or",
        "pass", "raise", "return", "try", "while", "with", "yield",
        "_", "case", "match", "type"
    ];

    /// <summary>The longest line that Ruff's formatter leaves as it is.</summary>
    public const int Width = 88;

    private PythonLanguage() { }

    /// <summary>
    /// The text of a docstring, on one line. Line feeds and invisible characters become spaces, and backslashes and quotes
    /// are escaped, so that nothing ends the docstring.
    /// </summary>
    public Code Docstring(string text) => Code.Escaped(StringLiteral.Blank(text).Trim().Replace("\\", "\\\\").Replace("\"", "\\\""));

    /// <summary>Writes - as _, so AC-MAP-001 gives AC_MAP_001. A keyword gets a final _, as PEP 8 advises.</summary>
    /// <exception cref="ArgumentException">The text is not a plain identifier once converted.</exception>
    public Code Identifier(string text)
    {
        var name = text.Replace('-', '_');
        return !IdentifierPattern().IsMatch(name) ? throw new ArgumentException($"'{text}' cannot be written as a Python identifier.", nameof(text))
            : Code.Escaped(Reserved.Contains(name) ? name + "_" : name);
    }

    /// <summary>
    /// A string literal with the quotes that Ruff chooses: double, unless single ones need fewer escapes. Control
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
        }, code => code > 0xFFFF ? $@"\U{code:x8}" : $@"\u{code:x4}") + quote);
    }

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex IdentifierPattern();
}
