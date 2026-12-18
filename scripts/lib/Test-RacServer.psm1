#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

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
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Rac,
        [string]$Framework = 'net10.0',
        [string]$Configuration = 'Release',
        [string]$Target,
        [int]$Repeat = 3,
        [TimeSpan]$Timeout = [TimeSpan]::FromMinutes(10)
    )
    if (-not $Rac) { $Rac = [IO.Path]::Combine($WorkspaceRoot, 'src', 'RaC.Cli', 'bin', $Configuration, 'net11.0', 'rac.dll') }
    if (-not (Test-Path -LiteralPath $Rac)) { throw "No rac at $Rac. Build the solution first: dotnet build RaC.slnx -c $Configuration." }
    $arguments = @('lsp', '--workspace', $WorkspaceRoot, '--framework', $Framework, '--configuration', $Configuration) + @(if ($Target) { '--target', $Target })
    $start = [Diagnostics.ProcessStartInfo]::new($(if ($Rac.EndsWith('.dll')) { 'dotnet' } else { $Rac }))
    if ($Rac.EndsWith('.dll')) { $start.ArgumentList.Add($Rac) }
    foreach ($argument in $arguments) { $start.ArgumentList.Add($argument) }
    $start.UseShellExecute = $false
    $start.RedirectStandardInput = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.WorkingDirectory = $WorkspaceRoot
    $process = [Diagnostics.Process]::Start($start)
    $errors = $process.StandardError.ReadToEndAsync()
    $client = [RacServerClient]::new($process)
    try {
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $client.Request('initialize', @{ processId = $PID; rootUri = ([Uri]$WorkspaceRoot).AbsoluteUri; capabilities = @{}
            initializationOptions = @{ framework = $Framework; configuration = $Configuration } }, $Timeout) | Out-Null
        $client.Notify('initialized', @{})
        $graph = $client.WaitFor('rac/graphChanged', { param($g) $g.state -in 'ready', 'failed' }, $Timeout)
        if ($graph.state -ne 'ready') { throw "The server cannot read the workspace: $($graph.message)" }
        $first = $clock.Elapsed

        $path = [IO.Path]::Combine($WorkspaceRoot, 'examples', 'Saga', 'Saga.Rac', 'Saga.Specification.cs')
        $uri = ([Uri]$path).AbsoluteUri
        $text = [IO.File]::ReadAllText($path)
        $anchor = 'IControlledBy<RetrySwitch>,'
        if (-not $text.Contains($anchor)) { throw "$path no longer declares FEAT_PAYMENT_RETRY with $anchor." }
        $changed = $text.Replace($anchor, "$anchor ISatisfies<REQ_004_Cancel_Unanswered_Payments>,")
        $client.Notify('textDocument/didOpen', @{ textDocument = @{ uri = $uri; languageId = 'csharp'; version = 1; text = $text } })
        $hasEdge = { param($g) @($g.edges | Where-Object { $_.from -eq 'SAGA:FEAT-PAYMENT-RETRY' -and $_.relation -eq 'satisfies' -and $_.to -eq 'SAGA:REQ-004' }).Count -gt 0 }
        $times = @()
        $version = 1
        for ($i = 0; $i -lt $Repeat; $i++) {
            $clock.Restart()
            $client.Notify('textDocument/didChange', @{ textDocument = @{ uri = $uri; version = ++$version }; contentChanges = @(@{ text = $changed }) })
            $drawn = $client.WaitFor('rac/graphChanged', $hasEdge, [TimeSpan]::FromMinutes(2))
            $times += [Math]::Round($clock.Elapsed.TotalMilliseconds)
            $client.Notify('textDocument/didChange', @{ textDocument = @{ uri = $uri; version = ++$version }; contentChanges = @(@{ text = $text }) })
            $client.WaitFor('rac/graphChanged', { param($g) -not (& $hasEdge $g) }, [TimeSpan]::FromMinutes(2)) | Out-Null
        }
        if ([IO.File]::ReadAllText($path) -ne $text) { throw "The server wrote $path." }
        [pscustomobject]@{
            Mode = if ($Target) { "container ($Target)" } else { 'host' }
            Framework = $Framework
            FirstGraphSeconds = [Math]::Round($first.TotalSeconds, 1)
            Nodes = @($drawn.nodes).Count
            Edges = @($drawn.edges).Count
            Sites = @($drawn.sites).Count
            Diagnostics = @($drawn.diagnostics).Count
            EdgeMilliseconds = $times
        }
    }
    catch {
        throw "$($_.Exception.Message)`nServer log:`n$(if ($process.HasExited) { $errors.Result } else { '(still running)' })"
    }
    finally {
        if (-not $process.HasExited) {
            try {
                $client.Request('shutdown', $null, [TimeSpan]::FromSeconds(30)) | Out-Null
                $client.Notify('exit', $null)
            } catch { }
            if (-not $process.WaitForExit(30000)) { $process.Kill($true) }
        }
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
            $this.Pending.Add($this.Read($deadline))
        }
        return $null
    }

    hidden [object] Read([DateTime]$deadline) {
        $length = -1
        while ($true) {
            $line = $this.ReadLine($deadline)
            if ($line -eq '') { break }
            if ($line.StartsWith('Content-Length:')) { $length = [int]$line.Substring(15).Trim() }
        }
        $body = [byte[]]::new($length)
        $read = 0
        while ($read -lt $length) {
            $count = $this.Output.ReadAsync($body, $read, $length - $read).GetAwaiter().GetResult()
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
