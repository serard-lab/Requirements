#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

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
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [ValidateSet('test', 'check', 'build')][string[]]$Step = @('build', 'check', 'test')
    )
    $extension = [IO.Path]::Combine($WorkspaceRoot, 'tools', 'vscode-rac')
    if (-not (Test-Path -LiteralPath ([IO.Path]::Combine($extension, 'package.json')) -PathType Leaf)) { throw "No extension at $extension." }
    # The tests load the bundle that the build writes, so the build comes first.
    $Step = @('build', 'check', 'test' | Where-Object { $Step -contains $_ })
    if ($Step -contains 'test') {
        # The traces of RaC's own checks.
        $missing = @('net10.0', 'net11.0' | ForEach-Object { [IO.Path]::Combine($WorkspaceRoot, '.rac', "trace.$_.json") } |
            Where-Object { -not (Test-Path -LiteralPath $_ -PathType Leaf) })
        if ($missing.Count) { throw "The tests need $($missing -join ' and '). Run scripts/Test-Solution.ps1 -Checks first." }
        $bundle = [IO.Path]::Combine($extension, 'dist', 'render.cjs')
        if ($Step -notcontains 'build' -and -not (Test-Path -LiteralPath $bundle -PathType Leaf)) { throw "The tests need $bundle. Add -Step build." }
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
