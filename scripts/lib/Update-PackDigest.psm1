#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The verifier's messages (src/RaC.Scaffold/Verification/PackVerifier.cs). They are English whatever the test runner's language.
$script:changedOutput = '^(?<pack>[a-z0-9][a-z0-9.-]*): the output of version (?<version>[a-z0-9][a-z0-9.-]*) changed\. Raise its generator version \((?<generator>[^)]*)\), then set its output to (?<digest>sha256:[0-9a-f]{64})\.$'
$script:caseProblem = '^(?<pack>[a-z0-9][a-z0-9.-]*) (?<case>[a-z0-9.-]+/[a-z0-9.-]+(/[a-z0-9.-]+)?): (?<problem>.+)$'

function Get-PackVerification {
    <#
    .SYNOPSIS
    Runs the golden file test of every built-in template pack and returns what the verifier reports.
    .DESCRIPTION
    Runs PackTests.OutputMatchesTheGoldenFiles of tests/RaC.Scaffold.Tests for one framework. Returns an object with
    Changes, one per version whose output digest changed, and Problems, the golden files that differ, are missing or
    are extra, and the profiles without a golden case.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release'
    )
    $project = [IO.Path]::Combine($WorkspaceRoot, 'tests', 'RaC.Scaffold.Tests')
    $output = @(& dotnet test $project -c $Configuration -f $Framework --nologo --filter 'FullyQualifiedName~PackTests.OutputMatchesTheGoldenFiles' 2>&1 |
        ForEach-Object { "$_".Trim() })
    $exitCode = $LASTEXITCODE
    $changes = @(foreach ($line in $output) {
        if ($line -match $script:changedOutput) {
            [pscustomobject]@{ Pack = $Matches.pack; Version = $Matches.version; Generator = $Matches.generator; Digest = $Matches.digest }
        }
    }) | Sort-Object Pack, Version -Unique
    $problems = @($output -match $script:caseProblem | Sort-Object -Unique)
    if ($exitCode -ne 0 -and -not $changes -and -not $problems) {
        throw "dotnet test failed before the golden files were compared (exit $exitCode):`n$(($output | Select-Object -Last 30) -join "`n")"
    }
    [pscustomobject]@{ Changes = @($changes); Problems = $problems }
}

function Get-PackVersionPattern {
    <#
    .SYNOPSIS
    The pattern of a version's declaration: its name, its generator and its output digest, as the first arguments.
    #>
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)][string]$Version)
    '(?<head>\(\s*"' + [regex]::Escape($Version) + '"\s*,\s*"(?<generator>[^"]+)"\s*,\s*)"(?<digest>sha256:[0-9a-f]{64})"'
}

function Find-PackVersionRecord {
    <#
    .SYNOPSIS
    Finds the C# declaration of a pack version, such as new("ts7", "1.1.0", "sha256:..."), in src/RaC.Templates.*.
    .DESCRIPTION
    Returns the file and the generator and digest written there. Throws unless exactly one declaration names the version.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Version
    )
    $pattern = Get-PackVersionPattern -Version $Version
    $source = [IO.Path]::Combine($WorkspaceRoot, 'src')
    $found = @(foreach ($pack in Get-ChildItem -LiteralPath $source -Directory -Filter 'RaC.Templates.*') {
        foreach ($file in Get-ChildItem -LiteralPath $pack.FullName -Recurse -File -Filter '*.cs' | Where-Object FullName -notmatch '[\\/](bin|obj|Golden)[\\/]') {
            foreach ($match in [regex]::Matches([IO.File]::ReadAllText($file.FullName), $pattern)) {
                [pscustomobject]@{ Path = $file.FullName; Generator = $match.Groups['generator'].Value; Digest = $match.Groups['digest'].Value }
            }
        }
    })
    if ($found.Count -ne 1) { throw "Expected one declaration of version '$Version' in src/RaC.Templates.*, found $($found.Count)." }
    $found[0]
}

function Get-CommittedGenerator {
    <#
    .SYNOPSIS
    Returns the generator version that the last commit declares for a pack version, or null when it has none.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$Version
    )
    $relative = [IO.Path]::GetRelativePath($WorkspaceRoot, $Path) -replace '\\', '/'
    $text = (& git -C $WorkspaceRoot show "HEAD:$relative" 2>$null) -join "`n"
    if ($LASTEXITCODE -ne 0) { return $null }
    $match = [regex]::Match($text, '\(\s*"' + [regex]::Escape($Version) + '"\s*,\s*"(?<generator>[^"]+)"')
    if ($match.Success) { $match.Groups['generator'].Value } else { $null }
}

function Update-PackDigest {
    <#
    .SYNOPSIS
    Writes the output digests that the golden file test reports into the template packs' version declarations.
    .DESCRIPTION
    The golden files must already match the generated files byte for byte: when any differs, is missing or is extra, or
    a profile has no golden case, nothing is written and the problems are thrown. Returns one object per changed version.
    Raising its generator version stays your decision; Warning says when it is still the one of the last commit.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Framework = 'net11.0'
    )
    $verification = Get-PackVerification -WorkspaceRoot $WorkspaceRoot -Framework $Framework
    if ($verification.Problems.Count) {
        throw "The golden files do not match the generated files, so no digest was written. Fix the golden files or the templates first:`n$($verification.Problems -join "`n")"
    }
    foreach ($change in $verification.Changes) {
        $record = Find-PackVersionRecord -WorkspaceRoot $WorkspaceRoot -Version $change.Version
        $committed = Get-CommittedGenerator -WorkspaceRoot $WorkspaceRoot -Path $record.Path -Version $change.Version
        $text = [IO.File]::ReadAllText($record.Path)
        # Only this version's declaration: another one can have the same generator and digest, such as a new placeholder.
        $updated = [regex]::Replace($text, (Get-PackVersionPattern -Version $change.Version), "`${head}`"$($change.Digest)`"")
        if ($updated -ne $text -and $PSCmdlet.ShouldProcess($record.Path, "Set the output of $($change.Pack) $($change.Version) to $($change.Digest)")) {
            [IO.File]::WriteAllText($record.Path, $updated, [Text.UTF8Encoding]::new($false))
        }
        [pscustomobject]@{
            Pack      = $change.Pack
            Version   = $change.Version
            Generator = $record.Generator
            Old       = $record.Digest
            New       = $change.Digest
            Path      = $record.Path
            Warning   = if ($committed -and $committed -eq $record.Generator) { "Generator $($record.Generator) is the committed one. Raise it: the output changed." }
        }
    }
    # git show fails for a file that is not committed yet. That is an answer, not a failure of this function.
    $global:LASTEXITCODE = 0
}

Export-ModuleMember -Function 'Get-PackVerification', 'Find-PackVersionRecord', 'Update-PackDigest'
