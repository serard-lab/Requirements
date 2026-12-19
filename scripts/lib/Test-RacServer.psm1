#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'ContainerEngine.psm1') -ErrorAction Stop

function Test-RacServer {
    <#
    .SYNOPSIS
    Starts rac lsp on a workspace, as the VS Code extension does, and measures how fast it follows unsaved text.
    .DESCRIPTION
    Sends initialize, waits for the first graph, then sends the text of examples/Saga/Saga.Rac/Saga.Specification.cs with
    ISatisfies<REQ_004_Cancel_Unanswered_Payments> added to FEAT_PAYMENT_RETRY, without writing the file, and waits for the
    edge. It does this Repeat times, taking the relation away in between, and reports the time of each. Returns one object
    with the times, the size of the graph and the server's diagnostics. Throws when the server stops, sends no graph, or
    never draws the edge.
    .PARAMETER Rac
    The command that runs rac: an executable, or rac.dll, which runs with dotnet. Defaults to the solution's build.
    .PARAMETER Target
    rac to run the server in the rac container, with the workspace mounted read-only. Empty runs it on this computer.
    .PARAMETER DiscardBuild
    With Target rac, the container builds from the start instead of reusing the build kept in its named volume.
    .PARAMETER Changed
    A file of the workspace, relative to its root, that is reported as changed on disk once the edits are measured, as
    the editor's file watcher does, without writing it. The server runs with --rebuild-on-change and builds the file's
    projects again; the result gives them, the failed ones and the time.
    .PARAMETER LogPath
    A file to write the server's log to, which the extension shows in its RaC output channel.
    .PARAMETER Abandon
    With Target rac, kills rac and its process tree once the edits are measured, as a debugger does when it stops the
    editor, instead of closing the server. Then waits for the container of this run to go away by itself, and gives the
    time. Throws when it is still there a minute later.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Rac,
        [string]$Framework = 'net10.0',
        [string]$Configuration = 'Release',
        [string]$Target,
        [switch]$DiscardBuild,
        [string]$Changed,
        [string]$LogPath,
        [switch]$Abandon,
        [int]$Repeat = 3,
        [TimeSpan]$Timeout = [TimeSpan]::FromMinutes(10)
    )
    if (-not $PSCmdlet.ShouldProcess($WorkspaceRoot, 'Start rac lsp and measure live edits')) { return }
    if (-not $Rac) { $Rac = [IO.Path]::Combine($WorkspaceRoot, 'src', 'RaC.Cli', 'bin', $Configuration, 'net11.0', 'rac.dll') }
    $Rac = [IO.Path]::GetFullPath($Rac, $WorkspaceRoot)
    if (-not (Test-Path -LiteralPath $Rac)) { throw "No rac at $Rac. Build the solution first: dotnet build RaC.slnx -c $Configuration." }
    if ($DiscardBuild -and -not $Target) { throw 'DiscardBuild needs Target rac: on this computer, the server reads the workspace''s own build.' }
    if ($Abandon -and -not $Target) { throw 'Abandon needs Target rac: only a container can be left behind.' }
    # The containers that rac runs carry this label (ContainerEngine.Label). Those that ran before this one are not its own.
    $label = 'label=io.rac.run=1'
    $engine = if ($Abandon) { Resolve-ContainerEngine -WorkspaceRoot $WorkspaceRoot }
    $before = if ($Abandon) { @(& $engine ps -q --filter $label) }
    if ($Changed -and -not (Test-Path -LiteralPath ([IO.Path]::Combine($WorkspaceRoot, $Changed)))) { throw "No file $Changed in $WorkspaceRoot." }
    $arguments = @('lsp', '--workspace', $WorkspaceRoot, '--framework', $Framework, '--configuration', $Configuration) +
        @(if ($Target) { '--target', $Target }) + @(if ($DiscardBuild) { '--discard-build' }) + @(if ($Changed) { '--rebuild-on-change' })
    $start = [Diagnostics.ProcessStartInfo]::new($(if ($Rac.EndsWith('.dll')) { 'dotnet' } else { $Rac }))
    if ($Rac.EndsWith('.dll')) { $start.ArgumentList.Add($Rac) }
    foreach ($argument in $arguments) { $start.ArgumentList.Add($argument) }
    $start.UseShellExecute = $false
    # Without a console window, as the extension starts it: rac then starts podman without one too, through its pipes.
    $start.CreateNoWindow = $true
    $start.RedirectStandardInput = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.WorkingDirectory = $WorkspaceRoot
    $process = [Diagnostics.Process]::Start($start)
    $errors = $process.StandardError.ReadToEndAsync()
    $client = [RacServerClient]::new($process)
    try {
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $rootUri = if ($Target) { 'file:///work' } else { ([Uri]$WorkspaceRoot).AbsoluteUri }
        $client.Request('initialize', @{ processId = $PID; rootUri = $rootUri; capabilities = @{}
            initializationOptions = @{ framework = $Framework; configuration = $Configuration } }, $Timeout) | Out-Null
        $client.Notify('initialized', @{})
        $graph = $client.WaitFor('rac/graphChanged', { param($g) $g.state -in 'ready', 'failed' }, $Timeout)
        if ($graph.state -ne 'ready') { throw "The server cannot read the workspace: $($graph.message)" }
        $first = $clock.Elapsed

        $path = [IO.Path]::Combine($WorkspaceRoot, 'examples', 'Saga', 'Saga.Rac', 'Saga.Specification.cs')
        $uri = "$rootUri/examples/Saga/Saga.Rac/Saga.Specification.cs"
        $text = [IO.File]::ReadAllText($path)
        $anchor = 'IControlledBy<RetrySwitch>,'
        if (-not $text.Contains($anchor)) { throw "$path no longer declares FEAT_PAYMENT_RETRY with $anchor." }
        $edited = $text.Replace($anchor, "$anchor ISatisfies<REQ_004_Cancel_Unanswered_Payments>,")
        $client.Notify('textDocument/didOpen', @{ textDocument = @{ uri = $uri; languageId = 'csharp'; version = 1; text = $text } })
        $hasEdge = {
            param($g)
            foreach ($edge in $g.edges) {
                if ($edge.from -eq 'SAGA:FEAT-PAYMENT-RETRY' -and $edge.relation -eq 'satisfies' -and $edge.to -eq 'SAGA:REQ-004') { return $true }
            }
            return $false
        }
        $times = @()
        $version = 1
        for ($i = 0; $i -lt $Repeat; $i++) {
            $clock.Restart()
            $client.Notify('textDocument/didChange', @{ textDocument = @{ uri = $uri; version = ++$version }; contentChanges = @(@{ text = $edited }) })
            $drawn = $client.WaitFor('rac/graphChanged', $hasEdge, [TimeSpan]::FromMinutes(2))
            $times += [Math]::Round($clock.Elapsed.TotalMilliseconds)
            $client.Notify('textDocument/didChange', @{ textDocument = @{ uri = $uri; version = ++$version }; contentChanges = @(@{ text = $text }) })
            $client.WaitFor('rac/graphChanged', { param($g) -not (& $hasEdge $g) }, [TimeSpan]::FromMinutes(2)) | Out-Null
        }
        $rebuild = $null
        if ($Changed) {
            $clock.Restart()
            $changedUri = "$rootUri/$($Changed.Replace('\', '/'))"
            $client.Notify('workspace/didChangeWatchedFiles', @{ changes = @(@{ uri = $changedUri; type = 2 }) })
            $started = $client.WaitFor('rac/building', { param($b) @($b.projects).Count -gt 0 }, [TimeSpan]::FromMinutes(1))
            $ended = $client.WaitFor('rac/building', { param($b) @($b.projects).Count -eq 0 }, $Timeout)
            $rebuild = [pscustomobject]@{
                Projects = @($started.projects) -join ', '
                Failed = @($ended.failed) -join ', '
                Reloaded = $ended.reloaded
                BuildSeconds = $ended.seconds
                TotalSeconds = [Math]::Round($clock.Elapsed.TotalSeconds, 1)
            }
        }
        $memory = $client.Request('rac/memory', $null, [TimeSpan]::FromSeconds(30))
        if ([IO.File]::ReadAllText($path) -cne $text) { throw "The server wrote $path." }
        $abandoned = $null
        if ($Abandon) {
            $process.Kill($true)
            $process.WaitForExit()
            $clock.Restart()
            do {
                Start-Sleep -Seconds 1
                $left = @(& $engine ps -q --filter $label | Where-Object { $_ -and $_ -notin $before })
            } while ($left.Count -and $clock.Elapsed -lt [TimeSpan]::FromMinutes(1))
            if ($left.Count) { throw "The container $($left -join ', ') is still there $([Math]::Round($clock.Elapsed.TotalSeconds)) s after rac was killed." }
            $abandoned = [Math]::Round($clock.Elapsed.TotalSeconds, 1)
        }
        else {
            $client.Request('shutdown', $null, [TimeSpan]::FromSeconds(30)) | Out-Null
            $client.Notify('exit', $null)
            $process.StandardInput.Close()
            if (-not $process.WaitForExit(30000)) { throw 'The server did not stop after exit.' }
        }
        if ($LogPath) { [IO.File]::WriteAllText([IO.Path]::GetFullPath($LogPath, $WorkspaceRoot), $errors.Result) }
        if (-not $Abandon -and $process.ExitCode -ne 0) { throw "The server exited with $($process.ExitCode)." }
        [pscustomobject]@{
            Mode = if ($Target) { "container ($Target, $(if ($DiscardBuild) { 'build discarded' } else { 'build kept' }))" } else { 'host' }
            Framework = $Framework
            FirstGraphSeconds = [Math]::Round($first.TotalSeconds, 1)
            Nodes = @($drawn.nodes).Count
            Edges = @($drawn.edges).Count
            Sites = @($drawn.sites).Count
            Diagnostics = @($drawn.diagnostics).Count
            EdgeMilliseconds = $times
            WorkingSetMiB = [Math]::Round($memory.workingSetBytes / 1MB)
            Rebuild = $rebuild
            AbandonedContainerSeconds = $abandoned
        }
    }
    catch {
        $process.StandardInput.Close()
        throw "$($_.Exception.Message)`nServer log:`n$(if ($process.WaitForExit(30000)) { $errors.Result } else { '(still running)' })"
    }
    finally {
        if (-not $process.HasExited) { $process.Kill($true) }
        $process.Dispose()
    }
}

# The client side of the LSP base protocol over the server's standard streams. Notifications that arrive while waiting
# for something else are kept, in order.
class RacServerClient {
    hidden [Diagnostics.Process]$Process
    hidden [IO.Stream]$Output
    hidden [int]$Next = 0
    hidden [Collections.Generic.List[object]]$Pending = [Collections.Generic.List[object]]::new()

    RacServerClient([Diagnostics.Process]$process) {
        $this.Process = $process
        $this.Output = $process.StandardOutput.BaseStream
    }

    hidden [void] Send([hashtable]$message) {
        $body = [Text.Encoding]::UTF8.GetBytes(($message | ConvertTo-Json -Depth 20 -Compress))
        $stream = $this.Process.StandardInput.BaseStream
        $header = [Text.Encoding]::ASCII.GetBytes("Content-Length: $($body.Length)`r`n`r`n")
        $stream.Write($header, 0, $header.Length)
        $stream.Write($body, 0, $body.Length)
        $stream.Flush()
    }

    [void] Notify([string]$method, $parameters) {
        $this.Send(@{ jsonrpc = '2.0'; method = $method; params = $parameters })
    }

    [object] Request([string]$method, $parameters, [TimeSpan]$timeout) {
        $id = ++$this.Next
        $this.Send(@{ jsonrpc = '2.0'; id = $id; method = $method; params = $parameters })
        $deadline = [DateTime]::UtcNow + $timeout
        while ($true) {
            $message = $this.Read($deadline)
            if ($message.PSObject.Properties['id'] -and $message.id -eq $id) {
                if ($message.PSObject.Properties['error']) { throw "$method failed: $($message.error.message)" }
                return $message.result
            }
            $this.Pending.Add($message)
        }
        return $null
    }

    [object] WaitFor([string]$method, [scriptblock]$match, [TimeSpan]$timeout) {
        $deadline = [DateTime]::UtcNow + $timeout
        while ($true) {
            $found = $null
            foreach ($message in $this.Pending) {
                if ($message.PSObject.Properties['method'] -and $message.method -eq $method -and (& $match $message.params)) { $found = $message; break }
            }
            if ($found) {
                # What came before the match is over: a later wait looks only at what follows.
                $this.Pending.RemoveRange(0, $this.Pending.IndexOf($found) + 1)
                return $found.params
            }
            try { $this.Pending.Add($this.Read($deadline)) }
            catch { throw "Waiting for $method after $([Math]::Round($timeout.TotalSeconds)) s: $($_.Exception.Message)" }
        }
        return $null
    }

    hidden [object] Read([DateTime]$deadline) {
        $length = -1
        while ($true) {
            $line = $this.ReadLine($deadline)
            if ($line -eq '') { break }
            if ($line.StartsWith('Content-Length:')) { $length = [int]$line.Substring(15).Trim() }
            elseif (-not $line.StartsWith('Content-Type:')) { throw "Unexpected server output: $line" }
        }
        if ($length -lt 0) { throw 'Missing Content-Length.' }
        $body = [byte[]]::new($length)
        $read = 0
        while ($read -lt $length) {
            $task = $this.Output.ReadAsync($body, $read, $length - $read)
            $left = $deadline - [DateTime]::UtcNow
            if ($left -le [TimeSpan]::Zero -or -not $task.Wait($left)) { throw 'Timed out reading the server response.' }
            $count = $task.Result
            if ($count -eq 0) { throw 'The server stopped.' }
            $read += $count
        }
        return [Text.Encoding]::UTF8.GetString($body) | ConvertFrom-Json -Depth 50
    }

    hidden [string] ReadLine([DateTime]$deadline) {
        $bytes = [Collections.Generic.List[byte]]::new()
        $one = [byte[]]::new(1)
        while ($true) {
            $task = $this.Output.ReadAsync($one, 0, 1)
            $left = $deadline - [DateTime]::UtcNow
            if ($left -le [TimeSpan]::Zero -or -not $task.Wait($left)) { throw 'Timed out waiting for the server.' }
            if ($task.Result -eq 0) { throw 'The server stopped.' }
            if ($one[0] -eq 10) { return [Text.Encoding]::ASCII.GetString($bytes.ToArray()).TrimEnd("`r") }
            $bytes.Add($one[0])
        }
        return $null
    }
}

Export-ModuleMember -Function Test-RacServer
