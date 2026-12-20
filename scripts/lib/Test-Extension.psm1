#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The console programs below a process that show a window, as "name (pid)", such as a podman that the RaC server starts
# when it has no console of its own. Only the descendants count, so another editor's windows do not.
function Get-ConsoleWindow {
    param([Parameter(Mandatory)][int]$Ancestor)
    $children = @{}
    foreach ($entry in Get-CimInstance Win32_Process -Property ProcessId, ParentProcessId) {
        $children[[int]$entry.ParentProcessId] += @([int]$entry.ProcessId)
    }
    $queue = [Collections.Generic.Queue[int]]::new()
    $queue.Enqueue($Ancestor)
    $seen = [Collections.Generic.HashSet[int]]::new()
    while ($queue.Count) {
        $id = $queue.Dequeue()
        if (-not $seen.Add($id)) { continue }
        foreach ($child in @($children[$id])) { if ($null -ne $child) { $queue.Enqueue($child) } }
        if ($id -eq $Ancestor) { continue }
        $found = Get-Process -Id $id -ErrorAction SilentlyContinue
        if ($found -and $found.ProcessName -in 'podman', 'docker', 'dotnet', 'rac', 'pwsh', 'powershell', 'cmd' -and $found.MainWindowHandle -ne 0) {
            "$($found.ProcessName) ($id)"
        }
    }
}

function Invoke-EditorTest {
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Extension,
        [Parameter(Mandatory)][string]$Mode,
        [string]$Rac,
        [string]$CodePath,
        [switch]$DownloadCode
    )
    $rac = if ($Rac) { [IO.Path]::GetFullPath($Rac, $WorkspaceRoot) } else { [IO.Path]::Combine($WorkspaceRoot, 'src/RaC.Cli/bin/Release/net11.0/rac.dll') }
    if (-not (Test-Path -LiteralPath $rac)) { throw "Build the solution in Release before starting VS Code, or give -Rac. Missing $rac." }
    if (-not $PSCmdlet.ShouldProcess($WorkspaceRoot, "Run VS Code Insiders tests with the $Mode server")) { return }
    $profileDir = [IO.Path]::Combine($WorkspaceRoot, '.claude_tmp', "vscode-$Mode-$([Guid]::NewGuid().ToString('N'))")
    if ($DownloadCode) {
        if ($CodePath -or -not $IsLinux) { throw 'Use -DownloadCode on Linux without -CodePath.' }
        $install = [IO.Path]::Combine($profileDir, 'insiders')
        [IO.Directory]::CreateDirectory($install) | Out-Null
        $archive = [IO.Path]::Combine($profileDir, 'code-insiders.tar.gz')
        Invoke-WebRequest -Uri 'https://update.code.visualstudio.com/latest/linux-x64/insider' -OutFile $archive
        & tar -xzf $archive -C $install --strip-components=1
        if ($LASTEXITCODE) { throw 'Cannot unpack VS Code Insiders.' }
        $CodePath = [IO.Path]::Combine($install, 'code-insiders')
    }
    if (-not $CodePath) {
        $CodePath = if ($IsWindows) {
            $executable = 'Microsoft VS Code Insiders/Code - Insiders.exe'
            @("$env:LOCALAPPDATA/Programs/$executable", "$env:ProgramFiles/$executable") |
                Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        } else {
            Get-Command code-insiders -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source
        }
    }
    if (-not $CodePath -or -not (Test-Path -LiteralPath $CodePath -PathType Leaf)) { throw 'Set -CodePath to the VS Code Insiders executable.' }
    $result = [IO.Path]::Combine($profileDir, 'result.txt')
    $start = [Diagnostics.ProcessStartInfo]::new($CodePath)
    $start.WorkingDirectory = $WorkspaceRoot
    $start.UseShellExecute = $false
    if ($IsWindows) { $start.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden }
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.Environment['RAC_SERVER'] = $Mode
    $start.Environment['RAC_EXECUTABLE'] = $rac
    $start.Environment['RAC_TEST_RESULT'] = $result
    $start.Environment.Remove('ELECTRON_RUN_AS_NODE') | Out-Null
    if ($DownloadCode -and $env:GITHUB_ACTIONS -eq 'true') {
        # Ubuntu restricts user namespaces for the unpacked Insiders binary. Match @vscode/test-electron in CI.
        $start.ArgumentList.Add('--no-sandbox')
        $start.ArgumentList.Add('--disable-gpu-sandbox')
    }
    foreach ($arg in @("--user-data-dir=$profileDir", "--extensions-dir=$profileDir/extensions", '--disable-extensions',
            '--disable-workspace-trust', '--disable-updates', '--skip-welcome', '--skip-release-notes', '--disable-gpu',
            "--extensionDevelopmentPath=$Extension", "--extensionTestsPath=$Extension/host-test.js", $WorkspaceRoot)) {
        $start.ArgumentList.Add($arg)
    }
    $process = [Diagnostics.Process]::Start($start)
    try {
        # Electron can fail before the editor creates its profile logs or starts host-test.js.
        $process.BeginOutputReadLine()
        $stderr = $process.StandardError.ReadToEndAsync()
        # The server and the programs that it starts, such as podman, run without a window: watch for one meanwhile.
        $deadline = [DateTime]::UtcNow.AddMinutes(15)
        $windows = [Collections.Generic.SortedSet[string]]::new()
        while (-not $process.WaitForExit(1000)) {
            if ([DateTime]::UtcNow -gt $deadline) { $process.Kill($true); throw "VS Code timed out in $Mode mode." }
            if ($IsWindows) { foreach ($window in Get-ConsoleWindow -Ancestor $process.Id) { $windows.Add($window) | Out-Null } }
        }
        $summary = if (Test-Path -LiteralPath $result) { [IO.File]::ReadAllText($result) } else { "No result. See $profileDir/logs." }
        if ($windows.Count) { throw "VS Code ($Mode): a console window opened for $($windows -join ', '). $summary" }
        if ($process.ExitCode -ne 0 -or $summary -notlike 'Passed*') {
            # A surviving child can still hold the pipe open after the editor exits.
            if ($stderr.Wait(2000) -and $stderr.Result.Trim()) {
                $summary += "`n" + (($stderr.Result.Trim() -split '\r?\n' | Select-Object -Last 30) -join "`n")
            }
            throw "VS Code ($Mode) exited with $($process.ExitCode). $summary"
        }
        [pscustomobject]@{ Step = "VS Code ($Mode)"; Summary = $summary }
    }
    finally { $process.Dispose() }
}

function Test-Extension {
    <#
    .SYNOPSIS
    Installs, bundles, type-checks and tests the VS Code extension of tools/vscode-rac.
    .DESCRIPTION
    Runs npm ci, then the extension's build, check and test scripts, in that order: the tests load dist/render.cjs, which
    the build writes. They also read the traces that scripts/Test-Solution.ps1 -Checks writes in .rac, and the function
    throws before npm ci when one of these files is missing. The build also compiles ShiftState with the .NET SDK and
    stops on a bundled package whose license nobody has reviewed.
    Returns one object per step, with the last line of its output, and throws with the output of the first step that
    fails.
    .PARAMETER WorkspaceRoot
    Repository that holds tools/vscode-rac.
    .PARAMETER Step
    The npm scripts to run after npm ci, always in the order build, check, test. Defaults to all three.
    The editor step by itself reuses the bundle and defaults to the host server.
    .PARAMETER ServerMode
    Run the editor test once for each selected mode after the requested npm steps. On Windows, it fails when a console
    program under its VS Code shows a window.
    .PARAMETER Rac
    The rac that the editor test starts. Defaults to the solution's Release build of rac.dll.
    .PARAMETER SkipInstall
    Use the installed packages without running npm ci again.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [ValidateSet('test', 'check', 'build', 'editor')][string[]]$Step = @('build', 'check', 'test'),
        [ValidateSet('host', 'container')][string[]]$ServerMode,
        [string]$Rac,
        [string]$CodePath,
        [switch]$DownloadCode,
        [switch]$SkipInstall
    )
    $extension = [IO.Path]::Combine($WorkspaceRoot, 'tools', 'vscode-rac')
    if (-not (Test-Path -LiteralPath ([IO.Path]::Combine($extension, 'package.json')) -PathType Leaf)) { throw "No extension at $extension." }
    # The tests load the bundle that the build writes, so the build comes first.
    if ($Step -contains 'editor' -and -not $ServerMode) { $ServerMode = @('host') }
    $Step = @('build', 'check', 'test' | Where-Object { $Step -contains $_ })
    if ($Step -contains 'test' -or $ServerMode) {
        # The traces of RaC's own checks.
        $missing = @('net10.0', 'net11.0' | ForEach-Object { [IO.Path]::Combine($WorkspaceRoot, '.rac', "trace.$_.json") } |
            Where-Object { -not (Test-Path -LiteralPath $_ -PathType Leaf) })
        if ($missing.Count) { throw "The tests need $($missing -join ' and '). Run scripts/Test-Solution.ps1 -Checks first." }
        $bundle = [IO.Path]::Combine($extension, 'dist', 'render.cjs')
        if ($Step -notcontains 'build' -and -not (Test-Path -LiteralPath $bundle -PathType Leaf)) { throw "The tests need $bundle. Add -Step build." }
    }
    $commands = @()
    if ($Step.Count -and -not $SkipInstall) { $commands += , @('ci', '--no-audit', '--no-fund') }
    $commands += @($Step | ForEach-Object { , @('run', $_) })
    Push-Location -LiteralPath $extension
    try {
        foreach ($arguments in $commands) {
            $label = "npm $($arguments -join ' ')"
            if (-not $PSCmdlet.ShouldProcess($extension, $label)) { continue }
            $output = @(& npm @arguments 2>&1 | ForEach-Object { "$_" })
            if ($LASTEXITCODE -ne 0) { throw "$label exited with $LASTEXITCODE`:`n$($output -join "`n")" }
            [pscustomobject]@{ Step = $label; Summary = ($output | Where-Object { $_.Trim() } | Select-Object -Last 1) }
        }
    }
    finally { Pop-Location }
    foreach ($mode in $ServerMode) {
        Invoke-EditorTest -WorkspaceRoot $WorkspaceRoot -Extension $extension -Mode $mode -Rac $Rac -CodePath $CodePath -DownloadCode:$DownloadCode
    }
}

Export-ModuleMember -Function 'Test-Extension'
