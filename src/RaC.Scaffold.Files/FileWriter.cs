using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RaC.Scaffold.Files;

public enum FileAction
{
    Create,
    /// <summary>Rewrite a file that RaC generated and that nobody has edited.</summary>
    Update,
    /// <summary>Leave the file as it is: it is the user's, or it is already up to date.</summary>
    Preserve,
    /// <summary>The user must decide. Nothing in the workspace is written while a conflict remains.</summary>
    Conflict
}

/// <param name="Reason">Why there is a conflict, and what to do. Null otherwise.</param>
public sealed record FileChange(string Path, FileAction Action, string? Reason = null);

/// <summary>What a workspace was generated from.</summary>
/// <param name="Component">The specification's ID, such as BUILDER.</param>
/// <param name="Profile">The target, version and profile, such as rust/rust1100/nextest.</param>
/// <param name="Generator">The generator version of the profile's output.</param>
/// <param name="Specification">
/// The specification's project, relative to the workspace with / between folders, such as ../Builder.Rac/Builder.Rac.csproj:
/// what rac lsp builds for this workspace (<see cref="ScaffoldRecords"/>). Null when the specification was given as an assembly.
/// </param>
public sealed record WorkspaceOrigin(string Component, string Profile, string Generator, string? Specification = null)
{
    internal string Target => Profile.Split('/')[0];
}

/// <summary>
/// Writes planned files into a workspace. A file that belongs to the user is created once and never changed. A
/// generated file is rewritten only when it still has the content that RaC gave it, which <see cref="RecordFile"/> keeps.
/// </summary>
public sealed class FileWriter(string directory, WorkspaceOrigin origin)
{
    /// <summary>The record of what RaC wrote. It is committed with the workspace.</summary>
    public const string RecordFile = ".rac-scaffold.json";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, NewLine = "\n" };

    /// <param name="Generated">The hash of each generated file, by path.</param>
    /// <param name="Sources">The ID of the specification that each file was made for, such as a criterion's test, by path.</param>
    private sealed record Record(string Component, string Profile, string Generator,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Specification,
        SortedDictionary<string, string> Generated, SortedDictionary<string, string> Sources);

    /// <summary>Tells what would happen to each file. Nothing is written, and the directory need not exist.</summary>
    /// <exception cref="InvalidDataException">The workspace belongs to another component or target, or its record cannot be read.</exception>
    public IReadOnlyList<FileChange> Preview(FilePlan plan)
    {
        var record = ReadRecord();
        return [.. plan.Files.Select(file => Compare(file, record)), .. Orphans(plan, record)];
    }

    /// <summary>Writes what <see cref="Preview"/> tells, or nothing at all when there is a conflict.</summary>
    /// <exception cref="InvalidDataException">The workspace belongs to another component or target, or its record cannot be read.</exception>
    public IReadOnlyList<FileChange> Apply(FilePlan plan)
    {
        var changes = Preview(plan);
        if (changes.Any(change => change.Action == FileAction.Conflict)) return changes;
        foreach (var (file, change) in plan.Files.Zip(changes))
            if (change.Action is FileAction.Create or FileAction.Update) Write(file.Path, file.Content);

        // Last, so that an interrupted run leaves the old record. The next run finds the new files up to date.
        var record = JsonSerializer.Serialize(new Record(origin.Component, origin.Profile, origin.Generator, origin.Specification,
            Sorted(plan.Files.Where(file => file.Ownership == FileOwnership.Generated).Select(file => (file.Path, Hash(file.Content)))),
            Sorted(plan.Files.Where(file => file.SourceId != null).Select(file => (file.Path, file.SourceId!)))), Json) + "\n";
        if (!File.Exists(Full(RecordFile)) || Normal(File.ReadAllText(Full(RecordFile))) != record) Write(RecordFile, record);
        return changes;
    }

    private FileChange Compare(PlannedFile file, Record? record)
    {
        FileChange Conflict(string reason) => new(file.Path, FileAction.Conflict, reason);
        if (Obstacle(file.Path) is { } obstacle) return Conflict(obstacle);
        if (!File.Exists(Full(file.Path))) return new(file.Path, FileAction.Create);
        if (file.Ownership == FileOwnership.Scaffold) return new(file.Path, FileAction.Preserve);
        var current = File.ReadAllText(Full(file.Path));
        if (Normal(current) == file.Content) return new(file.Path, FileAction.Preserve);
        return record != null && record.Generated.TryGetValue(file.Path, out var hash) && hash == Hash(current)
            ? new(file.Path, FileAction.Update)
            : Conflict("RaC generates this file, but someone changed it or wrote another one. Move the changes elsewhere, then delete it.");
    }

    /// <summary>Files of an earlier run that the plan no longer has. RaC never deletes a file, so the user decides.</summary>
    private IEnumerable<FileChange> Orphans(FilePlan plan, Record? record)
    {
        if (record == null) yield break;
        var ids = plan.Files.Select(file => file.SourceId).OfType<string>().ToHashSet();
        var paths = plan.Files.Select(file => file.Path).ToHashSet();
        foreach (var (path, id) in record.Sources)
            if (!ids.Contains(id) && !paths.Contains(path) && File.Exists(Full(path)))
                yield return new(path, FileAction.Conflict, $"The specification no longer has {id}. Delete the file, or restore the criterion.");
        foreach (var path in record.Generated.Keys)
            if (!paths.Contains(path) && File.Exists(Full(path)))
                yield return new(path, FileAction.Conflict, "RaC no longer generates this file. Delete it.");
    }

    // A link inside the workspace could lead a write out of it.
    private string? Obstacle(string path)
    {
        for (var end = path.IndexOf('/'); end >= 0; end = path.IndexOf('/', end + 1))
        {
            var folder = path[..end];
            if (File.Exists(Full(folder))) return $"'{folder}' is a file, and a folder is needed there.";
            if (new DirectoryInfo(Full(folder)).LinkTarget != null) return $"'{folder}' is a link, and RaC does not write through links.";
        }
        return Directory.Exists(Full(path)) ? "A folder has this name."
            : new FileInfo(Full(path)).LinkTarget != null ? "It is a link, and RaC does not write through links." : null;
    }

    private Record? ReadRecord()
    {
        var path = Full(RecordFile);
        if (!File.Exists(path)) return null;
        Record? record;
        try { record = JsonSerializer.Deserialize<Record>(File.ReadAllText(path), Json); }
        catch (JsonException error) { throw new InvalidDataException($"{path} cannot be read: {error.Message}", error); }
        if (record is not { Component: not null, Profile: not null, Generated: not null, Sources: not null })
            throw new InvalidDataException($"{path} is incomplete.");
        var target = record.Profile.Split('/')[0];
        return record.Component == origin.Component && target == origin.Target ? record
            : throw new InvalidDataException($"{directory} holds the {target} workspace of {record.Component}, not the {origin.Target} workspace of {origin.Component}.");
    }

    // A temporary file, then a rename, so that no file is ever half written.
    private void Write(string path, string content)
    {
        var full = Full(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var temporary = full + ".rac-tmp";
        File.WriteAllText(temporary, content);
        File.Move(temporary, full, overwrite: true);
    }

    private string Full(string path) => Path.Combine(directory, path);

    // Git can give a text file CRLF on Windows. That is not an edit.
    private static string Normal(string text) => text.Replace("\r\n", "\n");

    private static string Hash(string text) => "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Normal(text))));

    private static SortedDictionary<string, string> Sorted(IEnumerable<(string Key, string Value)> pairs) =>
        new(pairs.ToDictionary(pair => pair.Key, pair => pair.Value), StringComparer.Ordinal);
}
