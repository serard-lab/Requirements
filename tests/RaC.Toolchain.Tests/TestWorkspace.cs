namespace RaC.Toolchain.Tests;

/// <summary>A temporary repository on the host.</summary>
public sealed class TestWorkspace : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("rac-test-").FullName;

    public TestWorkspace() => Directory.CreateDirectory(Path.Combine(Root, ".git"));

    public string Write(string path, string content)
    {
        var file = Path.GetFullPath(Path.Combine(Root, path)); // With this system's separators.
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
        return file;
    }

    public string Read(string path) => File.ReadAllText(Path.Combine(Root, path));

    public void Dispose() => Directory.Delete(Root, recursive: true);
}

/// <summary>Plays a container engine and records how it is called.</summary>
internal sealed class FakeEngine(Func<string, string[], CommandResult?>? respond = null) : ICommands
{
    public const string PodmanInfo = """{"host":{"cpus":4,"memTotal":8589934592},"version":{"Version":"6.2.1"}}""";
    public List<string> Calls { get; } = [];
    /// <summary>Runs when a step runs, and returns its exit code.</summary>
    public Func<string[], int> OnStep { get; set; } = _ => 0;

    public Task<int> ShowAsync(string program, IReadOnlyList<string> arguments, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        Calls.Add($"{program} {string.Join(' ', arguments)}");
        if (respond?.Invoke(program, [.. arguments]) is { } answer) return Task.FromResult(answer.ExitCode);
        var result = arguments.Contains("exec") ? OnStep([.. arguments]) : 0;
        cancel.ThrowIfCancellationRequested();
        return Task.FromResult(result);
    }

    public Task<CommandResult> RunAsync(string program, IReadOnlyList<string> arguments, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        lock (Calls) Calls.Add($"{program} {string.Join(' ', arguments)}");
        return Task.FromResult(respond?.Invoke(program, [.. arguments]) ?? new(0, arguments.Contains("info") ? PodmanInfo : "8.5.1", ""));
    }
}
