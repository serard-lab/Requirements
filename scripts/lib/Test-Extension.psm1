#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Test-Extension {
    <#
    .SYNOPSIS
    Installs, tests, type-checks and bundles the VS Code extension of tools/vscode-rac.
    .DESCRIPTION
    Runs npm ci, then the extension's test, check and build scripts, one after the other. The tests read the traces that
    scripts/Test-Solution.ps1 -Checks writes in .rac, and the function throws before npm ci when they are missing. The
    build also compiles ShiftState with the .NET SDK and stops on a bundled package whose license nobody has reviewed.
    Returns one object per step, with the last line of its output, and throws with the output of the first step that
    fails.
    .PARAMETER WorkspaceRoot
    Repository that holds tools/vscode-rac.
    .PARAMETER Step
    The npm scripts to run after npm ci. Defaults to test, check and build.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [ValidateSet('test', 'check', 'build')][string[]]$Step = @('test', 'check', 'build')
    )
    $extension = [IO.Path]::Combine($WorkspaceRoot, 'tools', 'vscode-rac')
    if (-not (Test-Path -LiteralPath ([IO.Path]::Combine($extension, 'package.json')) -PathType Leaf)) { throw "No extension at $extension." }
    # The tests read the traces of RaC's own checks.
    if ($Step -contains 'test') {
        $missing = @('net10.0', 'net11.0' | ForEach-Object { [IO.Path]::Combine($WorkspaceRoot, '.rac', "trace.$_.json") } |
            Where-Object { -not (Test-Path -LiteralPath $_ -PathType Leaf) })
        if ($missing.Count) { throw "The tests need $($missing -join ' and '). Run scripts/Test-Solution.ps1 -Checks first." }
    }
    $commands = @(, @('ci', '--no-audit', '--no-fund')) + @($Step | ForEach-Object { , @('run', $_) })
    Push-Location -LiteralPath $extension
    try {
        foreach ($arguments in $commands) {
            $label = "npm $($arguments -join ' ')"
            $output = @(& npm @arguments 2>&1 | ForEach-Object { "$_" })
            if ($LASTEXITCODE -ne 0) { throw "$label exited with $LASTEXITCODE`:`n$($output -join "`n")" }
            [pscustomobject]@{ Step = $label; Summary = ($output | Where-Object { $_.Trim() } | Select-Object -Last 1) }
        }
    }
    finally { Pop-Location }
}

Export-ModuleMember -Function 'Test-Extension'
