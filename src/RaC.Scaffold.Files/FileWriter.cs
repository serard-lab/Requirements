namespace RaC.Scaffold.Files;

public enum FileAction { Create, Preserve }

public sealed record FileChange(string Path, FileAction Action);

public sealed class FileWriter(string directory)
{
    /// <summary>Tells what would happen to each file. Nothing is written, and the directory need not exist.</summary>
    public IReadOnlyList<FileChange> Preview(FilePlan plan) =>
        [.. plan.Files.Select(file => new FileChange(file.Path,
            File.Exists(Path.Combine(directory, file.Path)) ? FileAction.Preserve : FileAction.Create))];
}
