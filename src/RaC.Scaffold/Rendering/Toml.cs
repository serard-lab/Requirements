using System.Text.RegularExpressions;

namespace RaC.Scaffold.Rendering;

/// <summary>
/// Writes TOML values, so that a template can write a TOML file, such as pyproject.toml or Cargo.toml, as code
/// without a value breaking its syntax.
/// </summary>
public static partial class Toml
{
    /// <summary>
    /// A basic string, in double quotes. TOML forbids control characters in it, and invisible ones would hide in the file,
    /// so both are escaped. Its escapes name Unicode scalar values only, so a lone surrogate becomes U+FFFD.
    /// </summary>
    public static Code String(string value) => Code.Escaped('"' + StringLiteral.Body(value, c => c switch
    {
        '"' or '\\' => "\\" + (char)c,
        '\n' => @"\n",
        '\r' => @"\r",
        '\t' => @"\t",
        _ => null
    }, code => code > 0xFFFF ? $@"\U{code:X8}" : $@"\u{code:X4}", _ => @"\uFFFD") + '"');

    /// <summary>A key: bare when it can be, such as result-requirements, quoted otherwise.</summary>
    public static Code Key(string key) => BareKey().IsMatch(key) ? Code.Escaped(key) : String(key);

    /// <summary>An array of strings on one line, such as ["tests"].</summary>
    public static Code Strings(IEnumerable<string> values) => Code.Of($"[{Code.Join(Code.Of($", "), values.Select(String))}]");

    [GeneratedRegex(@"\A[A-Za-z0-9_-]+\z")]
    private static partial Regex BareKey();
}
