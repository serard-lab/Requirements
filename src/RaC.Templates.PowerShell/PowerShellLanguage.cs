using System.Text;
using System.Text.RegularExpressions;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PowerShell;

/// <summary>Writes names and values as PowerShell.</summary>
public sealed partial class PowerShellLanguage : ILanguage
{
    public static PowerShellLanguage Instance { get; } = new();

    private PowerShellLanguage() { }

    /// <summary>
    /// Writes - as _, so AC-MAP-001 gives AC_MAP_001. A keyword needs no escape after $ or ., where PowerShell reads a
    /// name, so none is changed.
    /// </summary>
    /// <exception cref="ArgumentException">The text is not a plain identifier once converted.</exception>
    public Code Identifier(string text)
    {
        var name = text.Replace('-', '_');
        return IdentifierPattern().IsMatch(name) ? Code.Escaped(name)
            : throw new ArgumentException($"'{text}' cannot be written as a PowerShell identifier.", nameof(text));
    }

    /// <summary>
    /// A literal in single quotes, which take every character as it is. PowerShell also reads U+2018 to U+201B as single
    /// quotes, so they are doubled like '. Text with control or invisible characters, or a lone surrogate, is in double
    /// quotes instead, because only they can write them as escapes. There a backtick escapes $, which would start a
    /// variable, the backtick itself, " and U+201C to U+201E, which PowerShell reads as double quotes.
    /// </summary>
    public Code Literal(string value)
    {
        if (!StringLiteral.IsPlain(value))
            return Code.Escaped('"' + StringLiteral.Body(value, c => c switch
            {
                '$' or '`' or '"' or '\u201C' or '\u201D' or '\u201E' => "`" + (char)c,
                '\0' => "`0",
                '\n' => "`n",
                '\r' => "`r",
                '\t' => "`t",
                _ => null
            }, code => $"`u{{{code:x}}}") + '"');
        var result = new StringBuilder("'");
        foreach (var c in value) result.Append(c is '\'' or (>= '\u2018' and <= '\u201B') ? new string(c, 2) : c.ToString());
        return Code.Escaped(result.Append('\'').ToString());
    }

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex IdentifierPattern();
}
