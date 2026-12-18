#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Runs in a process of its own, so that the assemblies that it loads do not stay locked in this one. It prints the files
# that each profile of the pack plans for the fixture, as JSON.
$script:planner = {
    param([string]$Folder, [string]$Assembly, [string]$Fixture, [string]$ProfileName, [string]$Version)
    $ErrorActionPreference = 'Stop'
    $pack = [Reflection.Assembly]::LoadFrom([IO.Path]::Combine($Folder, $Assembly))
    $scaffold = [Reflection.Assembly]::LoadFrom([IO.Path]::Combine($Folder, 'RaC.Scaffold.dll'))
    $attribute = $pack.GetCustomAttributes($false) | Where-Object { $_.GetType().Name -eq 'RacTemplatePackAttribute' } | Select-Object -First 1
    if (-not $attribute) { throw "$Assembly declares no template pack." }
    $instance = [Activator]::CreateInstance($attribute.Pack)
    $fixtures = $scaffold.GetType('RaC.Scaffold.Verification.StandardFixtures').GetProperty('All').GetValue($null)
    if (-not $fixtures.ContainsKey($Fixture)) { throw "Unknown fixture $Fixture. Available: $(@($fixtures.Keys) -join ', ')." }
    $model = $fixtures[$Fixture]
    $plans = foreach ($profile in $instance.Profiles) {
        if ($ProfileName -and $profile.Name -ne $ProfileName) { continue }
        if ($Version -and $profile.Version.Name -ne $Version) { continue }
        [pscustomobject]@{
            Version = $profile.Version.Name
            Profile = $profile.Name
            Files   = @($profile.Plan($model).Files | ForEach-Object { [pscustomobject]@{ Path = $_.Path; Content = $_.Content } })
        }
    }
    ConvertTo-Json -InputObject @($plans) -Depth 5 -Compress
}

function Get-GoldenPlan {
    <#
    .SYNOPSIS
    Returns the files that each profile of a built template pack plans for a standard fixture.
    .DESCRIPTION
    Builds the pack, then loads src/RaC.Templates.<Pack>/bin/<Configuration>/<Framework>/ in a child PowerShell process.
    Returns one object per
    profile, with its Version, its Profile name, and its Files, each with a Path and a Content.
    .PARAMETER Pack
    The pack's project, by the end of its name: Rust, TypeScript, Python, PHP or CSharp. Case does not matter.
    .PARAMETER Version
    Only the profiles of this version of the pack, such as php85. All of them by default.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Pack,
        [Parameter(Mandatory)][string]$Fixture,
        [string]$ProfileName,
        [string]$Version,
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release'
    )
    $project = Get-ChildItem -LiteralPath ([IO.Path]::Combine($WorkspaceRoot, 'src')) -Directory -Filter 'RaC.Templates.*' |
        Where-Object { $_.Name.Substring('RaC.Templates.'.Length) -ieq $Pack } | Select-Object -First 1
    if (-not $project) { throw "No template pack project src/RaC.Templates.$Pack." }
    $folder = [IO.Path]::Combine($project.FullName, 'bin', $Configuration, $Framework)
    $assembly = "$($project.Name).dll"
    # The pack is built first: golden files planned by an older build of it would not match its sources.
    $build = @(& dotnet build $project.FullName -c $Configuration -f $Framework --nologo -v quiet 2>&1)
    if ($LASTEXITCODE -ne 0) { throw "dotnet build $($project.Name) failed:`n$(($build | Select-Object -Last 30) -join "`n")" }
    $json = & pwsh -NoProfile -NonInteractive -Command $script:planner -args $folder, $assembly, $Fixture, $ProfileName, $Version
    if ($LASTEXITCODE -ne 0) { throw "The pack could not plan the fixture $Fixture`:`n$($json -join "`n")" }
    @(($json -join "`n") | ConvertFrom-Json) | ForEach-Object { $_ | Add-Member -NotePropertyName Folder -NotePropertyValue $project.FullName -PassThru }
}

function New-GoldenCase {
    <#
    .SYNOPSIS
    Writes the golden files of a new golden case: what each profile of a pack generates for a standard fixture.
    .DESCRIPTION
    Writes <version>/<profile>/Golden/<fixture>/ in the pack's project, from the built pack. The golden files are then
    the pack's own, to review and to edit by hand: an existing case is not overwritten unless -Force is given.
    scripts/Test-GoldenWorkspace.ps1 then checks that the case compiles, runs and lints, and
    scripts/Update-PackDigest.ps1 records the new output. Returns one object per profile, with the folder written.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Pack,
        [Parameter(Mandatory)][string]$Fixture,
        [string]$ProfileName,
        [string]$Version,
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release',
        [switch]$Force
    )
    $plans = Get-GoldenPlan -WorkspaceRoot $WorkspaceRoot -Pack $Pack -Fixture $Fixture -ProfileName $ProfileName -Version $Version -Framework $Framework -Configuration $Configuration
    foreach ($plan in $plans) {
        $golden = [IO.Path]::Combine($plan.Folder, $plan.Version, $plan.Profile, 'Golden', $Fixture)
        if ((Test-Path -LiteralPath $golden) -and -not $Force) { throw "$golden exists. Give -Force to write it again." }
        if ($PSCmdlet.ShouldProcess($golden, "Write $($plan.Files.Count) golden files")) {
            if (Test-Path -LiteralPath $golden) { Remove-Item -LiteralPath $golden -Recurse -Force }
            foreach ($file in $plan.Files) {
                $path = [IO.Path]::Combine($golden, $file.Path)
                New-Item -ItemType Directory -Path (Split-Path $path -Parent) -Force | Out-Null
                # The verifier compares bytes: UTF-8 without a byte order mark, and the line endings as generated.
                [IO.File]::WriteAllText($path, $file.Content, [Text.UTF8Encoding]::new($false))
            }
        }
        [pscustomobject]@{ Pack = $Pack; Version = $plan.Version; Profile = $plan.Profile; Fixture = $Fixture; Folder = $golden; Files = $plan.Files.Count }
    }
}

Export-ModuleMember -Function 'Get-GoldenPlan', 'New-GoldenCase'
