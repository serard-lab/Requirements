using System.Runtime.CompilerServices;
using System.Text;

namespace RaC.Scaffold.Rendering;

/// <summary>
/// Text that is already valid in the language of the file it goes into. <see cref="Of"/> builds it from an interpolated
/// string whose holes accept only Code, so text from a specification cannot reach a file without passing through a
/// language's escaping: the compiler refuses a string in a hole.
/// </summary>
public sealed class Code
{
    public static Code Empty { get; } = new("");

    private Code(string text) => Text = text;

    public string Text { get; }

    /// <summary>
    /// Code written in a template: <c>Code.Of($$"""export const {{name}} = {{value}};""")</c>. Line feeds in the
    /// template become LF, whatever the line endings of the C# file.
    /// </summary>
    public static Code Of(ref CodeHandler code) => code.Build();

    /// <summary>Joins code, such as one entry per criterion.</summary>
    public static Code Join(Code separator, IEnumerable<Code> parts) => new(string.Join(separator.Text, parts.Select(part => part.Text)));

    /// <summary>The code line by line, so that a template can indent it.</summary>
    public IEnumerable<Code> Lines() => Text.Split('\n').Select(line => new Code(line));

    /// <summary>
    /// Marks text as valid code. Call it only in an <see cref="Languages.ILanguage"/>, which escapes the text first.
    /// </summary>
    public static Code Escaped(string text) => new(text);

    public override string ToString() => Text;
}

/// <summary>Builds <see cref="Code"/> from an interpolated string. Its holes take Code only.</summary>
[InterpolatedStringHandler]
public ref struct CodeHandler
{
    private readonly StringBuilder text;

    public CodeHandler(int literalLength, int formattedCount) => text = new(literalLength + formattedCount * 16);

    public readonly void AppendLiteral(string literal) => text.Append(literal.Replace("\r\n", "\n"));

    public readonly void AppendFormatted(Code code) => text.Append(code.Text);

    internal readonly Code Build() => Code.Escaped(text.ToString());
}
