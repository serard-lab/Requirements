using System.Text;

namespace RaC.Scaffold.Files;

/// <summary>
/// Writes several files as one change. Before a file is touched, its bytes are copied and the journal says so. When a
/// write fails, or when the process dies and the next run finds the journal, every file gets its bytes back.
/// </summary>
public sealed class FileTransaction
{
    private const string Journal = "journal.txt";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly string root, folder;
    private int count;

    /// <param name="root">The folder that the paths are relative to.</param>
    /// <param name="folder">The folder of the journal and of the copies, relative to the root. It exists only while a change is under way.</param>
    public FileTransaction(string root, string folder)
    {
        (this.root, this.folder) = (root, Path.Combine(root, folder));
        if (Directory.Exists(this.folder)) throw new IOException($"{folder} holds the journal of a change that did not end. Run the command again: it restores the files first.");
        Directory.CreateDirectory(this.folder);
    }

    /// <summary>Called before each file is written, with its path. A test throws from it, as a full disk would.</summary>
    public Action<string>? BeforeWrite { get; init; }

    /// <summary>Gives a file a content, and tells whether its bytes changed.</summary>
    public bool Write(string path, string content) => Write(path, Utf8.GetBytes(content));

    /// <summary>Gives a file its bytes as they are, for a file whose line ends and byte order mark belong to its author.</summary>
    public bool Write(string path, byte[] bytes)
    {
        var file = Path.Combine(root, path);
        if (File.Exists(file) && File.ReadAllBytes(file).AsSpan().SequenceEqual(bytes)) return false;
        Keep(path, file);
        BeforeWrite?.Invoke(path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, bytes);
        return true;
    }

    public void Delete(string path)
    {
        var file = Path.Combine(root, path);
        if (!File.Exists(file)) return;
        Keep(path, file);
        BeforeWrite?.Invoke(path);
        File.Delete(file);
    }

    // The copy first, then the line of the journal, then the write: whatever the journal names can be restored.
    private void Keep(string path, string file)
    {
        var copy = File.Exists(file) ? $"{++count}.bak" : "";
        if (copy.Length > 0) File.Copy(file, Path.Combine(folder, copy));
        File.AppendAllText(Path.Combine(folder, Journal), $"{path}\t{copy}\n", Utf8);
    }

    /// <summary>The change is whole: the copies are no longer needed.</summary>
    public void Commit() => Directory.Delete(folder, recursive: true);

    /// <summary>Gives every file its bytes back, and returns their paths.</summary>
    public IReadOnlyList<string> Rollback() => Restore(root, folder);

    /// <summary>Undoes a change that a process left unfinished, when there is one. Returns the paths that were restored.</summary>
    public static IReadOnlyList<string> Recover(string root, string folder) => Directory.Exists(Path.Combine(root, folder)) ? Restore(root, Path.Combine(root, folder)) : [];

    private static IReadOnlyList<string> Restore(string root, string folder)
    {
        var restored = new List<string>();
        var journal = Path.Combine(folder, Journal);
        // The last write first. A file that is named twice ends with its oldest bytes.
        foreach (var line in File.Exists(journal) ? File.ReadAllLines(journal).Reverse() : [])
        {
            if (line.Split('\t') is not [var path, var copy]) continue;
            var file = Path.Combine(root, path);
            if (copy.Length == 0) File.Delete(file);
            else if (File.Exists(Path.Combine(folder, copy))) File.Copy(Path.Combine(folder, copy), file, overwrite: true);
            restored.Add(path);
        }
        Directory.Delete(folder, recursive: true);
        return restored;
    }
}
