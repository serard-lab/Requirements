#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# How each package manager shows its requests. Local must not appear among them. Public must, or the check proves nothing.
$requests = @{
    rust       = @{ Command = 'cargo', 'fetch', '-v'; Local = 'crates\.io'; Public = $null } # The sample has no public crate.
    typescript = @{ Command = 'npm', 'install', '--loglevel=http'; Local = 'npmjs\.org/@rac-local'; Public = 'npmjs\.org/vitest' }
    python     = @{ Command = 'uv', 'sync', '-v'; Local = 'pypi\.org/simple/rac-sample'; Public = 'pypi\.org/simple/pytest' }
    php        = @{ Command = 'composer', 'install', '--no-interaction', '-vvv'; Local = 'packagist\.org/p2/rac-local'; Public = 'packagist\.org/p2/phpunit' }
    # PowerShell only looks in folders, so there is no request to watch.
}

function Test-Registry {
    <#
    .SYNOPSIS
    Checks the local registry of each language with the sample workspaces of tests/Registries.
    .PARAMETER WorkspaceRoot
    Repository that holds tests/Registries.
    .PARAMETER Target
    Languages to check. Defaults to every folder of tests/Registries.
    .PARAMETER Rac
    The rac executable. Defaults to .rac/bin/rac in the repository.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string[]]$Target,
        [string]$Rac
    )
    if (-not $Rac) { $Rac = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'bin', $IsWindows ? 'rac.exe' : 'rac') }
    if (-not (Test-Path -LiteralPath $Rac -PathType Leaf)) { throw "rac not found at $Rac. Run scripts/Initialize-Rac.ps1 first." }
    $samples = Join-Path $WorkspaceRoot 'tests/Registries'
    if (-not $Target) { $Target = (Get-ChildItem -LiteralPath $samples -Directory).Name }
    $failures = @()
    foreach ($name in $Target) {
        $source = Join-Path $samples $name
        if (-not (Test-Path -LiteralPath $source -PathType Container)) { throw "No sample for '$name' in $samples." }
        # Inside the repository, so that its .container.yaml applies. The nearest Registries folder is the one of the copy.
        $copy = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'registry-test', [guid]::NewGuid().ToString('N'))
        $problems = [Collections.Generic.List[string]]::new()
        $passed = [Collections.Generic.List[string]]::new()
        $invoke = {
            param([string]$Description, [int[]]$ExitCode, [string]$Expected, [string[]]$Arguments)
            $output = (& $Rac @Arguments 2>&1 | ForEach-Object { "$_" }) -join "`n"
            # Reports color parts of a value, which would split it.
            $output = $output -replace '\x1b\[[0-9;]*m'
            if ($LASTEXITCODE -notin $ExitCode) { $problems.Add("$Description`: exit code $LASTEXITCODE.`n$(($output -split "`n" | Select-Object -Last 25) -join "`n")") }
            elseif ($Expected -and $output -notmatch $Expected) { $problems.Add("$Description`: '$Expected' is not in the output.`n$(($output -split "`n" | Select-Object -Last 25) -join "`n")") }
            else { $passed.Add($Description) }
            $output
        }
        try {
            New-Item -ItemType Directory -Path (Join-Path $copy 'Registries') -Force | Out-Null
            Copy-Item -LiteralPath $source -Destination $copy -Recurse
            $base = [IO.Path]::Combine($copy, $name, 'Base')
            $app = [IO.Path]::Combine($copy, $name, 'App')
            # 3 when the installation fails, and 1 when there is none, as in PowerShell.
            $null = & $invoke 'fails without the package' (1, 3) 'rac.?(local.?)?sample.?base' ('test', '--workspace', $app)
            $null = & $invoke 'publishes Base' 0 'Published .+ 0\.1\.0' ('publish', '--workspace', $base)
            $null = & $invoke 'uses Base' 0 '' ('test', '--workspace', $app, '--all')
            if ($requests.ContainsKey($name)) {
                $watch = $requests[$name]
                # rac run installs the dependencies first, unless told not to: the watched command must be the one that does.
                $output = & $invoke 'shows its requests' 0 "$($watch.Public)" (@('run', '--no-install', '--workspace', $app, '--') + $watch.Command)
                if ($output -match $watch.Local) { $problems.Add("The public registry was asked for a local package: $($Matches[0])") }
                else { $passed.Add('keeps local names private') }
            }
            # .rac holds what was packed, which is not a source.
            $changed = @(Get-ChildItem -LiteralPath $base | Where-Object Name -NE '.rac' | Get-ChildItem -Recurse -File | Where-Object { (Get-Content -LiteralPath $_.FullName -Raw) -cmatch 'Hello' })
            if ($changed.Count -ne 1) { throw "Expected one file with 'Hello' in $base, found $($changed.Count)." }
            [IO.File]::WriteAllText($changed[0].FullName, [IO.File]::ReadAllText($changed[0].FullName).Replace('Hello', 'Changed'))
            $null = & $invoke 'publishes Base again' 0 'Published .+ 0\.1\.0' ('publish', '--workspace', $base)
            $null = & $invoke 'sees the change' 1 'Changed, RaC!' ('test', '--workspace', $app)
            $null = & $invoke 'publishes App' 0 'Published .+ 0\.1\.0' ('publish', '--workspace', $app)
            # doctor returns 1 for a problem of this computer, such as a machine with less memory than configured.
            $null = & $invoke 'lists both packages' (0, 1) 'Registry .+ 0\.1\.0, .+ 0\.1\.0' ('doctor', '--workspace', $app)
            [pscustomobject]@{ Target = $name; Passed = $passed.ToArray(); Problems = $problems.ToArray() }
            if ($problems.Count) { $failures += "${name}:`n  $($problems -join "`n  ")" }
        }
        finally {
            Remove-Item -LiteralPath $copy -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
    if ($failures.Count) { throw "Local registries that do not work:`n$($failures -join "`n")" }
    # Some runs of rac must fail here. Their exit code is not the outcome of this check.
    $global:LASTEXITCODE = 0
}

Export-ModuleMember -Function 'Test-Registry'
