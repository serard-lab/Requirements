namespace RaC.Interchange.Sysml;

internal enum TokenKind
{
    /// <summary>A word: a name or a keyword. Only the parser knows which.</summary>
    Word,
    /// <summary>A name between apostrophes, which is never a keyword.</summary>
    QuotedName,
    String,
    Number,
    Symbol,
    /// <summary>A /* */ comment, which is the text of a doc or of a comment element.</summary>
    Comment,
    End
}

/// <param name="Text">The word, the symbol, or the content of a quoted name, a string or a comment without its delimiters.</param>
internal sealed record Token(TokenKind Kind, string Text, SourceSpan Span)
{
    public bool Is(string symbolOrWord) => Kind is TokenKind.Symbol or TokenKind.Word && Text == symbolOrWord;
    public bool IsName => Kind is TokenKind.Word or TokenKind.QuotedName;
}

/// <summary>Cuts a SysML text into tokens. Notes, which start with //, are left out: they belong to no element.</summary>
internal sealed class Lexer(SourceFile file, List<SysmlDiagnostic> diagnostics)
{
    // The longest first, so that :>> is not read as :> and >.
    private static readonly string[] Symbols =
    [
        ":>>", "::>", "===", "!==", "::", ":>", ":=", "..", "**", "=>", "->", "==", "!=", "<=", ">=", "??",
        "{", "}", ";", ":", "=", "[", "]", ".", ",", "~", "@", "#", "<", ">", "(", ")", "*", "+", "-", "/", "%", "!", "?", "&", "|", "^", "$"
    ];

    private readonly string text = file.Text;
    private int position;
    private int line = 1;
    private int column = 1;

    public List<Token> Read()
    {
        var tokens = new List<Token>();
        while (true)
        {
            SkipBlanksAndNotes();
            if (position >= text.Length)
            {
                tokens.Add(new(TokenKind.End, "", Span(position, line, column)));
                return tokens;
            }
            tokens.Add(Next());
        }
    }

    private Token Next()
    {
        var (start, startLine, startColumn) = (position, line, column);
        var first = text[position];
        if (first == '/' && Peek(1) == '*')
        {
            var end = text.IndexOf("*/", position + 2, StringComparison.Ordinal);
            if (end < 0)
            {
                Advance(text.Length - position);
                diagnostics.Add(new("sysml-syntax", DiagnosticSeverity.Error, "This comment never ends: */ is missing.", Span(start, startLine, startColumn)));
                return new(TokenKind.Comment, text[(start + 2)..], Span(start, startLine, startColumn));
            }
            Advance(end + 2 - position);
            return new(TokenKind.Comment, text[(start + 2)..end], Span(start, startLine, startColumn));
        }
        if (first is '\'' or '"')
        {
            var content = new System.Text.StringBuilder();
            Advance(1);
            while (position < text.Length && text[position] != first && text[position] != '\n')
            {
                if (text[position] == '\\' && position + 1 < text.Length)
                {
                    content.Append(text[position + 1] switch { 'n' => '\n', 't' => '\t', 'r' => '\r', var other => other });
                    Advance(2);
                }
                else
                {
                    content.Append(text[position]);
                    Advance(1);
                }
            }
            if (position < text.Length && text[position] == first) Advance(1);
            else diagnostics.Add(new("sysml-syntax", DiagnosticSeverity.Error, $"This {(first == '"' ? "string" : "name")} never ends: {first} is missing.", Span(start, startLine, startColumn)));
            return new(first == '"' ? TokenKind.String : TokenKind.QuotedName, content.ToString(), Span(start, startLine, startColumn));
        }
        if (char.IsAsciiLetter(first) || first == '_')
        {
            while (position < text.Length && (char.IsAsciiLetterOrDigit(text[position]) || text[position] == '_')) Advance(1);
            return new(TokenKind.Word, text[start..position], Span(start, startLine, startColumn));
        }
        if (char.IsAsciiDigit(first))
        {
            while (position < text.Length && char.IsAsciiDigit(text[position])) Advance(1);
            // 1..2 is a range of two numbers, and 1.5 is one number.
            if (Peek(0) == '.' && char.IsAsciiDigit(Peek(1)))
            {
                Advance(1);
                while (position < text.Length && char.IsAsciiDigit(text[position])) Advance(1);
            }
            if (Peek(0) is 'e' or 'E' && (char.IsAsciiDigit(Peek(1)) || Peek(1) is '+' or '-' && char.IsAsciiDigit(Peek(2))))
            {
                Advance(2);
                while (position < text.Length && char.IsAsciiDigit(text[position])) Advance(1);
            }
            return new(TokenKind.Number, text[start..position], Span(start, startLine, startColumn));
        }
        foreach (var symbol in Symbols)
            if (string.CompareOrdinal(text, position, symbol, 0, symbol.Length) == 0)
            {
                Advance(symbol.Length);
                return new(TokenKind.Symbol, symbol, Span(start, startLine, startColumn));
            }
        Advance(1);
        diagnostics.Add(new("sysml-syntax", DiagnosticSeverity.Error, $"'{first}' is not a character of SysML.", Span(start, startLine, startColumn)));
        return new(TokenKind.Symbol, first.ToString(), Span(start, startLine, startColumn));
    }

    private void SkipBlanksAndNotes()
    {
        while (position < text.Length)
        {
            if (char.IsWhiteSpace(text[position])) Advance(1);
            else if (text[position] == '/' && Peek(1) == '/' && Peek(2) == '*')
            {
                var end = text.IndexOf("*/", position + 3, StringComparison.Ordinal);
                Advance((end < 0 ? text.Length : end + 2) - position);
            }
            else if (text[position] == '/' && Peek(1) == '/')
            {
                var end = text.IndexOf('\n', position);
                Advance((end < 0 ? text.Length : end) - position);
            }
            else return;
        }
    }

    private char Peek(int ahead) => position + ahead < text.Length ? text[position + ahead] : '\0';

    private void Advance(int count)
    {
        for (var index = 0; index < count; index++)
        {
            if (text[position++] == '\n')
            {
                line++;
                column = 1;
            }
            else column++;
        }
    }

    private SourceSpan Span(int start, int startLine, int startColumn) => new(file.Path, start, position - start, startLine, startColumn);
}
