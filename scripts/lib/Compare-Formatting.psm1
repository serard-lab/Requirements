#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module ([IO.Path]::Combine($PSScriptRoot, 'Install-PowerShellTool.psm1')) -ErrorAction Stop

function Compare-Formatting {
    <#
    .SYNOPSIS
    Returns what the formatter of a language would change in a folder, as a diff, without changing the folder.
    .DESCRIPTION
    The formatter runs on the machine: Prettier 3.10.3 through npx for typescript, Ruff 0.17.7 through uvx for python, the
    versions that scripts/Test-GoldenWorkspace.ps1 checks with, and for powershell the Invoke-Formatter of the
    PSScriptAnalyzer that the PowerShell pack pins, with the folder's PSScriptAnalyzerSettings.psd1, as build.ps1 -Task
    Analyze reads it. scripts/Install-PowerShellTool.ps1 installs that version. Prettier and Invoke-Formatter format a copy
    in .claude_tmp/formatting, which is then compared with the folder. Returns one object per file that would change, with
    its Path and its Diff.
    .PARAMETER Path
    The folder whose sources to compare, such as a workspace that rac scaffold wrote.
    .PARAMETER Target
    typescript, python or powershell.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][ValidateSet('typescript', 'python', 'powershell')][string]$Target
    )
    $folder = (Resolve-Path -LiteralPath $Path).ProviderPath
    $diff = switch ($Target) {
        'python' {
            Push-Location -LiteralPath $folder
            try { @(& uvx ruff@0.17.7 format --diff --no-cache 2>$null | ForEach-Object { "$_" }) } finally { Pop-Location }
        }
        'powershell' {
            $settings = [IO.Path]::Combine($folder, 'PSScriptAnalyzerSettings.psd1')
            if (-not (Test-Path -LiteralPath $settings -PathType Leaf)) { throw "$folder has no PSScriptAnalyzerSettings.psd1, which says how to format it." }
            $version = @(Get-PowerShellToolVersion -WorkspaceRoot $WorkspaceRoot | Where-Object Name -EQ 'PSScriptAnalyzer')[-1].Version
            Import-Module PSScriptAnalyzer -RequiredVersion $version -ErrorAction Stop
            $copy = [IO.Path]::Combine($WorkspaceRoot, '.claude_tmp', 'formatting', [guid]::NewGuid().ToString('N'))
            try {
                # Names that begin with a dot are left out, as build.ps1 leaves them out.
                $files = Get-ChildItem -LiteralPath $folder -Recurse -File -Include '*.ps1', '*.psm1', '*.psd1' |
                    Where-Object { [IO.Path]::GetRelativePath($folder, $_.FullName) -notmatch '(^|[\\/])\.' }
                foreach ($file in $files) {
                    $destination = [IO.Path]::Combine($copy, [IO.Path]::GetRelativePath($folder, $file.FullName))
                    New-Item -ItemType Directory -Path (Split-Path $destination -Parent) -Force | Out-Null
                    $text = [IO.File]::ReadAllText($file.FullName)
                    [IO.File]::WriteAllText($destination, (Invoke-Formatter -ScriptDefinition $text -Settings $settings))
                }
                if (Test-Path -LiteralPath $copy) {
                    @(& git -c core.autocrlf=false -c core.safecrlf=false diff --no-index --no-color -- $folder $copy 2>$null | ForEach-Object { "$_" })
                }
            } finally { Remove-Item -LiteralPath $copy -Recurse -Force -ErrorAction SilentlyContinue }
        }
        'typescript' {
            $copy = [IO.Path]::Combine($WorkspaceRoot, '.claude_tmp', 'formatting', [guid]::NewGuid().ToString('N'))
            New-Item -ItemType Directory -Path $copy -Force | Out-Null
            try {
                foreach ($file in Get-ChildItem -LiteralPath $folder -Recurse -File -Filter '*.ts' | Where-Object { $_.FullName -notmatch '[\\/]node_modules[\\/]' }) {
                    $destination = [IO.Path]::Combine($copy, [IO.Path]::GetRelativePath($folder, $file.FullName))
                    New-Item -ItemType Directory -Path (Split-Path $destination -Parent) -Force | Out-Null
                    Copy-Item -LiteralPath $file.FullName -Destination $destination
                }
                Push-Location -LiteralPath $copy
                try {
                    $written = @(& npx --yes prettier@3.10.3 --write '**/*.ts' 2>&1 | ForEach-Object { "$_" })
                    if ($LASTEXITCODE -ne 0) { throw "Prettier failed:`n$($written -join "`n")" }
                } finally { Pop-Location }
                @(& git -c core.autocrlf=false -c core.safecrlf=false diff --no-index --no-color -- $folder $copy 2>$null | ForEach-Object { "$_" })
            } finally { Remove-Item -LiteralPath $copy -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
    # One object per file: a section begins with its header.
    $file = $null
    $lines = @()
    $header = $(if ($Target -eq 'python') { '--- *' } else { 'diff --git *' })
    foreach ($line in @($diff) + $null) {
        if ($null -eq $line -or $line -like $header) {
            # A file that only the folder has was not formatted.
            if ($file -and $file -ne '/dev/null' -and $file -ne 'b/dev/null') { [pscustomobject]@{ Path = $file; Diff = $lines -join "`n" } }
            $file = $null
            $lines = @()
        }
        if ($null -eq $line) { break }
        if ($line -like '+++ *') { $file = $line.Substring(4).Trim() }
        $lines += $line
    }
}

Export-ModuleMember -Function 'Compare-Formatting'
