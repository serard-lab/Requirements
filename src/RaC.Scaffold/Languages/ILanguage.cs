using System.Text.RegularExpressions;
using RaC.Scaffold.Rendering;

namespace RaC.Scaffold.Languages;

/// <summary>
/// Writes text from a specification as code of one language. Templates insert text only through it, as <see cref="Code"/>.
/// Each template pack provides the language it writes.
/// </summary>
public interface ILanguage
{
    /// <exception cref="ArgumentException">The text cannot be written as a name.</exception>
    Code Identifier(string text);

    /// <summary>A string literal, with its quotes.</summary>
    Code Literal(string text);
}

/// <summary>Conversions that do not depend on the language.</summary>
public static partial class Naming
{
    /// <summary>Lower case, with - between words: RESULT gives result, AC-MAP-001 gives ac-map-001.</summary>
    /// <exception cref="ArgumentException">The text holds something other than ASCII letters, digits, - and _.</exception>
    public static string Kebab(string text)
    {
        var kebab = text.ToLowerInvariant().Replace('_', '-');
        return KebabName().IsMatch(kebab) ? kebab
            : throw new ArgumentException($"'{text}' cannot be written in kebab case. Use ASCII letters, digits, - and _ only, starting with a letter.");
    }

    /// <summary>The words of the kebab form, each with a capital: RESULT gives Result, ORDER-SAGA and order_saga give OrderSaga.</summary>
    /// <exception cref="ArgumentException">The text holds something other than ASCII letters, digits, - and _.</exception>
    public static string Pascal(string text) =>
        string.Concat(Kebab(text).Split('-', StringSplitOptions.RemoveEmptyEntries).Select(word => char.ToUpperInvariant(word[0]) + word[1..]));

    /// <summary>
    /// An ID as the name of a file, such as AC-MAP-001 in tests/AC-MAP-001.Tests.ps1: the ID as it is, which keeps two
    /// IDs apart where Pascal case would not, as with AC-1-2 and AC-12.
    /// </summary>
    /// <exception cref="ArgumentException">The text holds something other than ASCII letters, digits, - and _.</exception>
    public static string FileName(string text)
    {
        Kebab(text);
        return text;
    }

    [GeneratedRegex(@"\A[a-z][a-z0-9-]*\z")]
    private static partial Regex KebabName();
}
