using System.Text;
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
    public Code Docstring(string text) => Code.Escaped(string.Concat(text.Select(c => char.IsControl(c) || Invisible().IsMatch(c.ToString()) ? ' ' : c))
        .Trim().Replace("\\", "\\\\").Replace("\"", "\\\""));

    /// <summary>Writes - as _, so AC-MAP-001 gives AC_MAP_001. A keyword gets a final _, as PEP 8 advises.</summary>
    /// <exception cref="ArgumentException">The text is not a plain identifier once converted.</exception>
    public Code Identifier(string text)
    {
        var name = text.Replace('-', '_');
        return !IdentifierPattern().IsMatch(name) ? throw new ArgumentException($"'{text}' cannot be written as a Python identifier.", nameof(text))
            : Code.Escaped(Reserved.Contains(name) ? name + "_" : name);
    }

    /// <summary>A string literal with the quotes that Ruff chooses: double, unless single ones need fewer escapes.</summary>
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

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex IdentifierPattern();

    [GeneratedRegex(@"[\p{Cf}\p{Zl}\p{Zp}]")]
    private static partial Regex Invisible();
}
