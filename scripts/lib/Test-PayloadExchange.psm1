#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Invoke-RacDesign and Get-RacCli; Invoke-WorkspaceLinter and Read-TestResult.
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'Test-DesignGeneration.psm1')) -ErrorAction Stop
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'Test-GoldenWorkspace.psm1')) -ErrorAction Stop

# The plan of the Saga fixture that each language generates, and so the shared package Contracts with it.
$script:plans = [ordered]@{
    csharp     = 'Orders'
    php        = 'Payments'
    powershell = 'Payments'
    python     = 'Payments'
    rust       = 'Orders'
    typescript = 'Orders'
}

function Get-FixturePlan {
    <#
    .SYNOPSIS
    Returns the plan of the Saga fixture that targets a language, such as Orders for csharp.
    .PARAMETER Target
    The language.
    #>
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)][string]$Target)
    $plan = $script:plans[$Target]
    if (-not $plan) { throw "No plan of the fixture targets '$Target'." }
    $plan
}

function Test-PackageConformance {
    <#
    .SYNOPSIS
    Lints one generated shared package and runs its payload tests, which must all pass.
    .DESCRIPTION
    C# is built and tested with the .NET SDK of this computer; another language runs its linters and rac test in its
    container. Returns the linters that ran, the tests and the problems.
    .PARAMETER Rac
    The rac executable.
    .PARAMETER Package
    The folder of the package's workspace.
    .PARAMETER Target
    Its language.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Rac,
        [Parameter(Mandatory)][string]$Package,
        [Parameter(Mandatory)][string]$Target
    )
    $problems = [Collections.Generic.List[string]]::new()
    $linters = @()
    $tests = @()
    $name = Split-Path $Package -Leaf
    if ($Target -eq 'csharp') {
        $log = @(& dotnet test $Package -c Release --nologo 2>&1 | ForEach-Object { "$_" })
        if ($LASTEXITCODE -ne 0) { $problems.Add("dotnet test $name failed:`n$(($log | Select-Object -Last 40) -join "`n")") }
        $results = [IO.Path]::Combine($Package, '.rac', 'test-results')
        $tests = @(if (Test-Path -LiteralPath $results) { Read-TestResult -Path $results })
    }
    else {
        foreach ($lint in Invoke-WorkspaceLinter -Rac $Rac -Workspace $Package) {
            $linters += $lint.Linter
            if (-not $lint.Passed) { $problems.Add("$($lint.Linter) does not accept ${name}:`n$(($lint.Output | Select-Object -Last 30) -join "`n")") }
        }
        $log = @(& $Rac test --workspace $Package 2>&1 | ForEach-Object { "$_" })
        if ($LASTEXITCODE -ne 0) { $problems.Add("rac test $name failed:`n$(($log | Select-Object -Last 40) -join "`n")") }
        $results = [IO.Path]::Combine($Package, '.rac', 'test-results')
        $tests = @(if (Test-Path -LiteralPath $results) { Read-TestResult -Path $results })
    }
    if (-not $tests.Count) { $problems.Add("$name wrote no test result.") }
    foreach ($test in $tests | Where-Object Failed) { $problems.Add("$($test.Name) failed in ${name}: $($test.Message)") }
    [pscustomobject]@{ Linters = $linters; Tests = @($tests | ForEach-Object Name); Problems = @($problems) }
}

function Test-PayloadExchange {
    <#
    .SYNOPSIS
    Generates the shared package of the messages in each language, and checks that each one reads and writes every
    payload of the system as the others do.
    .DESCRIPTION
    On a copy of a system workspace under .rac/payload-exchange, the designs are accepted, then for each language the
    plan that targets it is generated with the shared packages that it imports. Each package holds a codec of its
    messages and one test per payload of models/payloads: a valid payload is read and written again, which must give
    the same JSON value; an invalid one must be refused. Every test must pass in every language: since all of them agree
    on the same payloads, any two of them can exchange the messages. Returns one object per language, and throws when
    there is a problem.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Manifest,
        [string[]]$Target = @($script:plans.Keys),
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release',
        [switch]$NoBuild,
        [switch]$Keep,
        [switch]$PassThru
    )
    if (-not $Manifest) { $Manifest = [IO.Path]::Combine($WorkspaceRoot, 'tests', 'RaC.Modeling.Tests', 'Fixtures', 'Saga', 'models', 'plans.yaml') }
    $manifestPath = (Resolve-Path -LiteralPath $Manifest).ProviderPath
    $models = Split-Path $manifestPath -Parent
    $racDll = Get-RacCli -WorkspaceRoot $WorkspaceRoot -Framework $Framework -Configuration $Configuration -NoBuild:$NoBuild
    $windows = [Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT
    $rac = [IO.Path]::ChangeExtension($racDll, $(if ($windows) { '.exe' } else { $null }))

    $run = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'payload-exchange', [guid]::NewGuid().ToString('N'))
    $copy = [IO.Path]::Combine($run, 'workspace')
    $packagesBefore = $env:NUGET_PACKAGES
    $results = [Collections.Generic.List[object]]::new()
    try {
        New-Item -ItemType Directory -Path $copy -Force | Out-Null
        Copy-Item -LiteralPath $models -Destination ([IO.Path]::Combine($copy, (Split-Path $models -Leaf))) -Recurse
        $manifestCopy = [IO.Path]::Combine($copy, (Split-Path $models -Leaf), (Split-Path $manifestPath -Leaf))
        $env:NUGET_PACKAGES = [IO.Path]::Combine($run, 'nuget-packages')

        $derived = Invoke-RacDesign -Rac $racDll -Arguments 'derive', $manifestCopy -Expect 1
        $null = Invoke-RacDesign -Rac $racDll -Arguments 'apply', $manifestCopy, '--proposal', $derived.Answer.token

        foreach ($language in $Target) {
            $plan = Get-FixturePlan -Target $language
            $problems = [Collections.Generic.List[string]]::new()
            $packages = @()
            $checked = $null
            try {
                $preview = Invoke-RacDesign -Rac $racDll -Arguments 'generate', $manifestCopy, '--plan', $plan, '--target', $language -Expect 1
                $null = Invoke-RacDesign -Rac $racDll -Arguments 'apply', $manifestCopy, '--proposal', $preview.Answer.token
                $packages = @($preview.Answer.workspaces | Select-Object -SkipLast 1)
                if (-not $packages.Count) { $problems.Add("The plan $plan imports no shared package.") }
                foreach ($package in $packages) {
                    $checked = Test-PackageConformance -Rac $rac -Package ([IO.Path]::Combine($copy, $package.directory)) -Target $language
                    foreach ($problem in $checked.Problems) { $problems.Add($problem) }
                }
            }
            catch { $problems.Add("$_") }
            $results.Add([pscustomobject]@{
                    Target   = $language
                    Plan     = $plan
                    Packages = @($packages | ForEach-Object directory)
                    Linters  = if ($checked) { $checked.Linters } else { @() }
                    Tests    = if ($checked) { $checked.Tests } else { @() }
                    Problems = @($problems)
                })
        }
    }
    finally {
        $env:NUGET_PACKAGES = $packagesBefore
        if (-not $Keep) { Remove-Item -LiteralPath $run -Recurse -Force -ErrorAction SilentlyContinue }
        elseif ($results.Count) { foreach ($result in $results) { $result | Add-Member -NotePropertyName Folder -NotePropertyValue $copy } }
    }
    $failed = @($results | Where-Object { $_.Problems.Count })
    if ($failed.Count -and -not $PassThru) {
        throw "Some languages do not read and write the payloads as the system says:`n$(($failed | ForEach-Object { "$($_.Target): $($_.Problems -join "`n")" }) -join "`n")"
    }
    $results
}

Export-ModuleMember -Function 'Get-FixturePlan', 'Test-PackageConformance', 'Test-PayloadExchange'
