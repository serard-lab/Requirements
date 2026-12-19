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
    /// characters, or a lone surrogate, which UTF-8 cannot hold, is double-quoted instead, because only that form can write
    /// them as escapes.
    /// </summary>
    public Code Literal(string value) => StringLiteral.IsPlain(value)
        ? Code.Escaped("'" + value.Replace(@"\", @"\\").Replace("'", @"\'") + "'")
        : Code.Escaped('"' + StringLiteral.Body(value, c => c switch
        {
            // $ would start a variable, and \ an escape.
            '"' or '\\' or '$' => "\\" + (char)c,
            '\n' => @"\n",
            '\r' => @"\r",
            '\t' => @"\t",
            _ => null
        }, code => $@"\u{{{code:x}}}") + '"');

    /// <summary>Text for a line of a PHPDoc block: no control or invisible character, and no */, which would end it.</summary>
    public Code Comment(string text) => Code.Escaped(StringLiteral.Blank(text).Replace("*/", "* /").Trim());

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex IdentifierPattern();
}
