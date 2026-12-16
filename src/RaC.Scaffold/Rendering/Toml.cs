using System.Text;
using System.Text.RegularExpressions;

namespace RaC.Scaffold.Rendering;

/// <summary>
/// Writes TOML values, so that a template can write a TOML file, such as pyproject.toml or Cargo.toml, as code
/// without a value breaking its syntax.
/// </summary>
public static partial class Toml
{
    /// <summary>A basic string, in double quotes.</summary>
    public static Code String(string value)
    {
        var result = new StringBuilder().Append('"');
        foreach (var c in value)
        {
            if (c is '"' or '\\') result.Append('\\').Append(c);
            else if (c == '\n') result.Append(@"\n");
            else if (c == '\r') result.Append(@"\r");
            else if (c == '\t') result.Append(@"\t");
            // TOML forbids control characters in a basic string, and invisible ones would hide in the file.
            else if (char.IsControl(c) || Invisible().IsMatch(c.ToString())) result.Append($@"\u{(int)c:X4}");
            else result.Append(c);
        }
        return Code.Escaped(result.Append('"').ToString());
    }

    /// <summary>A key: bare when it can be, such as result-requirements, quoted otherwise.</summary>
    public static Code Key(string key) => BareKey().IsMatch(key) ? Code.Escaped(key) : String(key);

    /// <summary>An array of strings on one line, such as ["tests"].</summary>
    public static Code Strings(IEnumerable<string> values) => Code.Of($"[{Code.Join(Code.Of($", "), values.Select(String))}]");

    [GeneratedRegex(@"\A[A-Za-z0-9_-]+\z")]
    private static partial Regex BareKey();

    [GeneratedRegex(@"[\p{Cf}\p{Zl}\p{Zp}]")]
    private static partial Regex Invisible();
}
