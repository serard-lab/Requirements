using System.Globalization;
using System.Text;

namespace RaC.Scaffold.Rendering;

/// <summary>
/// Writes the characters of a quoted string, so that a language gives only its quote, the escapes it names and the form
/// of a numeric escape. It reads whole characters, so an invisible character above U+FFFF, such as a tag character, is
/// escaped like any other. A control or invisible character is escaped, because it would hide in the file or end a line
/// of it, and so is a lone half of a surrogate pair, because UTF-8 cannot hold one.
/// </summary>
public static class StringLiteral
{
    /// <summary>The text between the quotes.</summary>
    /// <param name="named">The escape that the language names for a character, such as \n for a line feed or \" for its quote, or null.</param>
    /// <param name="numeric">The escape of a code point, such as \u{200b}, for a control or invisible character that has no named escape.</param>
    /// <param name="lone">The escape of a lone surrogate. By default, the numeric escape of its value, for a language whose strings can hold one.</param>
    public static string Body(string value, Func<int, string?> named, Func<int, string> numeric, Func<char, string>? lone = null)
    {
        var result = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length;)
        {
            if (!Rune.TryGetRuneAt(value, i, out var rune))
            {
                result.Append(lone == null ? numeric(value[i]) : lone(value[i]));
                i++;
                continue;
            }
            i += rune.Utf16SequenceLength;
            if (named(rune.Value) is { } escape) result.Append(escape);
            else if (IsHidden(rune)) result.Append(numeric(rune.Value));
            else result.Append(rune.ToString());
        }
        return result.ToString();
    }

    /// <summary>
    /// Whether a character would hide in a file: a control character, a format character such as a direction mark or a tag
    /// character, or a line or paragraph separator.
    /// </summary>
    public static bool IsHidden(Rune rune) => Rune.IsControl(rune)
        || Rune.GetUnicodeCategory(rune) is UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

    /// <summary>
    /// Whether the text holds neither a hidden character nor a lone surrogate, so that a form of literal without escapes,
    /// such as single quotes in PHP and PowerShell, can hold it.
    /// </summary>
    public static bool IsPlain(string value)
    {
        for (var i = 0; i < value.Length;)
        {
            if (!Rune.TryGetRuneAt(value, i, out var rune) || IsHidden(rune)) return false;
            i += rune.Utf16SequenceLength;
        }
        return true;
    }

    /// <summary>The text with a space in place of each hidden character and lone surrogate, such as for a comment, which has no escapes.</summary>
    public static string Blank(string text)
    {
        var result = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length;)
        {
            if (!Rune.TryGetRuneAt(text, i, out var rune))
            {
                result.Append(' ');
                i++;
                continue;
            }
            i += rune.Utf16SequenceLength;
            result.Append(IsHidden(rune) ? " " : rune.ToString());
        }
        return result.ToString();
    }
}
