using System.Text;

namespace RaC.Scaffold.Files;

/// <summary>A replacement of a few characters of a text file.</summary>
/// <param name="Start">The offset of the first character that is replaced, from 0.</param>
/// <param name="Length">How many characters are replaced: 0 inserts.</param>
/// <param name="Text">What takes their place. A line end in it is written as the file writes its own.</param>
public readonly record struct TextEdit(int Start, int Length, string Text);

/// <summary>
/// Applies edits to the bytes of a file that its author wrote, so that every other byte stays: the line ends and a byte
/// order mark are kept, and a line that an edit adds ends as the lines of the file do.
/// </summary>
public static class TextPatch
{
    /// <summary>The bytes of a file with edits applied. Null when the bytes are not UTF-8, or when an edit is outside the text.</summary>
    /// <param name="normalized">
    /// Whether the offsets count the text with LF line ends, a CR LF pair being one character, as a reader that
    /// normalizes line ends gives them. Otherwise they count the text as it is, without its byte order mark.
    /// </param>
    /// <returns>The bytes, and their text: with LF line ends when the offsets are normalized, as it is otherwise.</returns>
    public static (byte[] Bytes, string Text)? Apply(byte[] bytes, IEnumerable<TextEdit> edits, bool normalized)
    {
        var mark = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
        string raw;
        try
        {
            raw = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes, mark, bytes.Length - mark);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
        // Where each character of the text that the offsets count is in the raw text. A CR LF pair is one line end, at its CR.
        var places = new List<int>(raw.Length + 1);
        for (var index = 0; index < raw.Length; index++)
        {
            places.Add(index);
            if (normalized && raw[index] == '\r' && index + 1 < raw.Length && raw[index + 1] == '\n') index++;
        }
        places.Add(raw.Length);
        var lineEnd = raw.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var text = new StringBuilder(raw);
        var end = int.MaxValue;
        foreach (var edit in edits.OrderByDescending(edit => edit.Start))
        {
            if (edit.Start < 0 || edit.Start + edit.Length >= places.Count || edit.Start + edit.Length > end) return null;
            var (from, to) = (places[edit.Start], places[edit.Start + edit.Length]);
            text.Remove(from, to - from).Insert(from, edit.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", lineEnd, StringComparison.Ordinal));
            end = edit.Start;
        }
        var result = text.ToString();
        return ([.. bytes.AsSpan(0, mark), .. new UTF8Encoding(false).GetBytes(result)], normalized ? result.Replace("\r\n", "\n", StringComparison.Ordinal) : result);
    }
}
