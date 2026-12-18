using System.Text;
using System.Text.RegularExpressions;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PHP;

/// <summary>Writes names and values as PHP.</summary>
public sealed partial class PhpLanguage : ILanguage
{
    public static PhpLanguage Instance { get; } = new();

    // Keywords, and the reserved names of types. PHP compares them without case.
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "__halt_compiler", "abstract", "and", "array", "as", "break", "callable", "case", "catch", "class", "clone", "const",
        "continue", "declare", "default", "die", "do", "echo", "else", "elseif", "empty", "enddeclare", "endfor", "endforeach",
        "endif", "endswitch", "endwhile", "enum", "eval", "exit", "extends", "final", "finally", "fn", "for", "foreach",
        "function", "global", "goto", "if", "implements", "include", "include_once", "instanceof", "insteadof", "interface",
        "isset", "list", "match", "namespace", "new", "or", "print", "private", "protected", "public", "readonly", "require",
        "require_once", "return", "static", "switch", "throw", "trait", "try", "unset", "use", "var", "while", "xor", "yield",
        "bool", "false", "float", "int", "iterable", "mixed", "never", "null", "object", "parent", "self", "string", "true", "void"
    };

    private PhpLanguage() { }

    /// <summary>Writes - as _, so AC-MAP-001 gives AC_MAP_001. A reserved word gets a final _.</summary>
    /// <exception cref="ArgumentException">The text is not a plain identifier once converted.</exception>
    public Code Identifier(string text)
    {
        var name = text.Replace('-', '_');
        return !IdentifierPattern().IsMatch(name) ? throw new ArgumentException($"'{text}' cannot be written as a PHP identifier.", nameof(text))
            : Code.Escaped(Reserved.Contains(name) ? name + "_" : name);
    }

    /// <summary>
    /// A single-quoted literal, as PER-CS prefers, where only ' and \ are escaped. Text with control or invisible
    /// characters is double-quoted instead, because only that form can write them as escapes.
    /// </summary>
    public Code Literal(string value)
    {
        if (!value.Any(NeedsEscape) && !HasBrokenPair(value))
            return Code.Escaped("'" + value.Replace(@"\", @"\\").Replace("'", @"\'") + "'");
        var result = new StringBuilder().Append('"');
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsSurrogatePair(value, i)) result.Append(c).Append(value[++i]);
            // $ would start a variable, and \ an escape.
            else if (c is '"' or '\\' or '$') result.Append('\\').Append(c);
            else if (c == '\n') result.Append(@"\n");
            else if (c == '\r') result.Append(@"\r");
            else if (c == '\t') result.Append(@"\t");
            else if (NeedsEscape(c) || char.IsSurrogate(c)) result.Append($@"\u{{{(int)c:x}}}");
            else result.Append(c);
        }
        return Code.Escaped(result.Append('"').ToString());
    }

    /// <summary>Text for a line of a PHPDoc block: no control or invisible character, and no */, which would end it.</summary>
    public Code Comment(string text) =>
        Code.Escaped(string.Concat(text.Select(c => NeedsEscape(c) ? ' ' : c)).Replace("*/", "* /").Trim());

    private static bool NeedsEscape(char c) => char.IsControl(c) || Invisible().IsMatch(c.ToString());

    // A lone half of a surrogate pair cannot be written in UTF-8, so it is escaped too.
    private static bool HasBrokenPair(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            if (char.IsSurrogatePair(value, i)) i++;
            else if (char.IsSurrogate(value[i])) return true;
        }
        return false;
    }

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex IdentifierPattern();

    [GeneratedRegex(@"[\p{Cf}\p{Zl}\p{Zp}]")]
    private static partial Regex Invisible();
}
