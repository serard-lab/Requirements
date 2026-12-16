using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace RaC.Toolchain;

public sealed record CommandResult(int ExitCode, string Output, string Error)
{
    /// <summary>The exit code reported when the program itself was not found.</summary>
    public const int NotFound = -1;
}

/// <summary>Runs host programs. Tests replace it, so they need no container engine.</summary>
public interface ICommands
{
    /// <summary>Runs a program that prints to this console.</summary>
    Task<int> ShowAsync(string program, IReadOnlyList<string> arguments, CancellationToken cancel);

    /// <summary>Runs a program and returns what it printed.</summary>
    Task<CommandResult> RunAsync(string program, IReadOnlyList<string> arguments, CancellationToken cancel);
}

/// <summary>The engine, an image or a preparation step failed, so no check could give a result.</summary>
public sealed class ToolchainException(string message) : Exception(message);

public sealed class HostCommands : ICommands
{
    public async Task<int> ShowAsync(string program, IReadOnlyList<string> arguments, CancellationToken cancel)
    {
        using var process = Start(new(program, arguments));
        if (process == null) return CommandResult.NotFound;
        await WaitAsync(process, cancel);
        return process.ExitCode;
    }

    public async Task<CommandResult> RunAsync(string program, IReadOnlyList<string> arguments, CancellationToken cancel)
    {
        using var process = Start(new(program, arguments)
        {
            RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        });
        if (process == null) return new(CommandResult.NotFound, "", $"{program} is not installed");
        var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var error = process.StandardError.ReadToEndAsync(CancellationToken.None);
        await WaitAsync(process, cancel);
        return new(process.ExitCode, await output, await error);
    }

    private static Process? Start(ProcessStartInfo start)
    {
        start.UseShellExecute = false;
        try { return Process.Start(start); }
        catch (Win32Exception) { return null; }
    }

    private static async Task WaitAsync(Process process, CancellationToken cancel)
    {
        try { await process.WaitForExitAsync(cancel); }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { } // It already ended.
            await process.WaitForExitAsync(CancellationToken.None);
            throw;
        }
    }
}
