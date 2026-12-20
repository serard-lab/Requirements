using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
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

/// <param name="output">
/// Where the programs that would print to this console print instead, such as standard error when standard output carries
/// a protocol. A command run with <see cref="ToolchainRunner.Interactive"/> keeps the console, as it is the one that speaks it.
/// </param>
public sealed class HostCommands(TextWriter? output = null) : ICommands
{
    public async Task<int> ShowAsync(string program, IReadOnlyList<string> arguments, CancellationToken cancel)
    {
        if (output == null || arguments.Contains(ToolchainRunner.Interactive))
        {
            using var shown = Start(new(program, arguments));
            if (shown == null) return CommandResult.NotFound;
            await WaitAsync(shown, cancel);
            return shown.ExitCode;
        }
        using var process = Start(new(program, arguments)
        {
            RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        });
        if (process == null) return CommandResult.NotFound;
        void Print(object _, DataReceivedEventArgs line)
        {
            if (line.Data == null) return;
            lock (output) output.WriteLine(line.Data);
        }
        process.OutputDataReceived += Print;
        process.ErrorDataReceived += Print;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await WaitAsync(process, cancel);
        // The last lines are printed once the streams end.
        process.WaitForExit();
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
        start.CreateNoWindow = Windowless;
        try { return Process.Start(start); }
        catch (Win32Exception) { return null; }
    }

    // rac without a console of its own, such as rac lsp that the editor starts detached so that it can remove its container
    // after the protocol ends: Windows would give each console program that it starts, such as podman, a console window
    // of its own, empty because its output goes through pipes. Without a window, a program still takes the pipes of rac.
    // In a terminal, the programs share its console, and print there.
    private static readonly bool Windowless = OperatingSystem.IsWindows() && GetConsoleWindow() == IntPtr.Zero;

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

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
