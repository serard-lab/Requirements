#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The independent reader of SysML text: a .NET tool that shares no code with RaC.Interchange.Sysml. THIRD-PARTY-NOTICES.md
# records the version that was tested, its licence and what it loses.
$script:checkerPackage = 'DemaConsulting.SysML2Tools.Tool'
$script:checkerCommand = 'sysml2tools'
$script:checkerVersion = '0.3.0'

# What SysML2Tools 0.3.0 keeps only as text, or drops, so that the facts of RaC about it have nothing to be compared with.
$script:notCompared = @(
    'the type of a conjugated port: the tool keeps its text and resolves nothing',
    'the payload of a flow: the tool keeps its text and resolves nothing',
    'the metadata of a flow, a message or a transition: the tool drops their body',
    'specializations and aliases: the tool keeps their text and resolves nothing',
    'what a transition accepts and the payload of a message: the tool keeps their text and resolves nothing',
    'the spaces of a guard: the tool keeps its tokens without them, so guards are compared without spaces'
)

function Install-SysmlChecker {
    <#
    .SYNOPSIS
    Installs the pinned version of SysML2Tools under .rac/tools of a workspace, and returns the path of its command.
    .DESCRIPTION
    The tool is installed with dotnet tool install --tool-path, from nuget.org, into .rac/tools/sysml2tools/<version>, which
    Git ignores. A version that is already there is left alone. Nothing is installed for the user or for the computer.
    .PARAMETER Version
    The version to install. The default is the one that THIRD-PARTY-NOTICES.md records as tested.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Version = $script:checkerVersion
    )
    $folder = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'tools', $script:checkerCommand, $Version)
    $command = [IO.Path]::Combine($folder, $script:checkerCommand + ($IsWindows ? '.exe' : ''))
    if (Test-Path -LiteralPath $command -PathType Leaf) { return $command }
    if (-not $PSCmdlet.ShouldProcess($folder, "Install $script:checkerPackage $Version")) { return $command }
    # The configuration of the repository maps every package to its local feed or to nuget.org: a tool needs nuget.org alone.
    $log = @(& dotnet tool install $script:checkerPackage --version $Version --tool-path $folder --source 'https://api.nuget.org/v3/index.json' --ignore-failed-sources 2>&1 | ForEach-Object { "$_" })
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $command -PathType Leaf)) { throw "dotnet tool install $script:checkerPackage $Version failed:`n$($log -join "`n")" }
    $command
}

function ConvertTo-SysmlFact {
    <#
    .SYNOPSIS
    Turns the model that sysml2tools export writes into the fact lines of rac design facts.
    .DESCRIPTION
    Returns one line per fact that the tool resolves, in the format of RaC.Interchange.Sysml.SysmlFacts: declare, type,
    direction, multiplicity, import, metadata, flow and message (the ends as text, without the payload), allocate,
    satisfy, verify, transition (its states, without what it accepts), guard (without spaces), entry and succession.
    Elements of the standard library are left out, as RaC leaves them out.
    .PARAMETER Export
    The JSON of sysml2tools export --format json, as ConvertFrom-Json -AsHashtable reads it.
    #>
    [CmdletBinding()]
    [OutputType([string[]])]
    param([Parameter(Mandatory)][hashtable]$Export)
    $facts = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
    # An exhibited state is a state usage of its part.
    $keywords = @{ 'enum value' = 'enum'; 'exhibit' = 'state' }
    $walk = {
        param($node, $owner)
        $name = $node['QualifiedName']
        switch ($node['$type']) {
            'package' { if ($name) { [void]$facts.Add("declare package $name") } }
            'definition' { if ($name) { [void]$facts.Add("declare $($node['DefinitionKeyword']) $name") } }
            'feature' {
                if ($name) {
                    $keyword = $node['FeatureKeyword']
                    [void]$facts.Add("declare $($keywords.ContainsKey($keyword) ? $keywords[$keyword] : $keyword) $name")
                    if ($node['Direction']) { [void]$facts.Add("direction $name $($node['Direction'].ToString().ToLowerInvariant())") }
                    if ($node['Multiplicity']) { [void]$facts.Add("multiplicity $name $($node['Multiplicity'])") }
                }
            }
            'import' {
                foreach ($edge in @($node['ResolvedEdges'])) {
                    [void]$facts.Add("import $owner $($edge['TargetQualifiedName'])$($node['IsWildcard'] ? '::*' : '')$($node['IsRecursive'] ? '::**' : '')")
                }
            }
            'metadata' {
                $definition = @($node['ResolvedEdges'] | Where-Object { $_['Kind'] -eq 10 } | ForEach-Object { $_['TargetQualifiedName'] }) | Select-Object -First 1
                if ($definition -and $owner) {
                    $values = @($node['Attributes'] | ForEach-Object { " $($_['Name'])=$($null -ne $_['StringValue'] ? $_['StringValue'] : $_['RawText'])" }) -join ''
                    [void]$facts.Add("metadata $owner $definition$values")
                }
            }
            'connection' {
                if ($node['ConnectionKeyword'] -in 'flow', 'message' -and $name) { [void]$facts.Add("$($node['ConnectionKeyword']) $name $($node['EndpointA']) $($node['EndpointB'])") }
            }
            'transition' {
                # A named transition between two states; without a name, an entry (no source) or a succession.
                $edge = @($node['ResolvedEdges'] | Where-Object { $_['Kind'] -eq 7 }) | Select-Object -First 1
                if ($name -and $edge) {
                    [void]$facts.Add("transition $name $($edge['SourceQualifiedName']) $($edge['TargetQualifiedName'])")
                    if ($node['Guard']) { [void]$facts.Add("guard $name $($node['Guard'])") }
                }
                elseif (-not $name -and -not $node['Source'] -and $node['Target'] -and $owner) { [void]$facts.Add("entry $owner ${owner}::$($node['Target'])") }
                elseif (-not $name -and $edge -and $owner) { [void]$facts.Add("succession $owner $($edge['SourceQualifiedName']) $($edge['TargetQualifiedName'])") }
            }
        }
        foreach ($edge in @($node['ResolvedEdges'])) {
            $source, $target = $edge['SourceQualifiedName'], $edge['TargetQualifiedName']
            if (-not $source -or -not $target) { continue }
            switch ($edge['Kind']) {
                1 { [void]$facts.Add("type $source $target") }
                # RaC names the requirement first, then what satisfies it.
                3 { [void]$facts.Add("satisfy $target $source") }
                4 { [void]$facts.Add("verify $source $target") }
                5 { [void]$facts.Add("allocate $source $target") }
            }
        }
        foreach ($child in @($node['Children'])) { if ($child) { & $walk $child ($name ? $name : $owner) } }
    }
    foreach ($root in $Export['Declarations'].GetEnumerator()) {
        if (-not $root.Key.Contains('::')) { & $walk $root.Value $null }
    }
    , [string[]]@($facts)
}

function Test-ModelInterchange {
    <#
    .SYNOPSIS
    Reads the system of a workspace with RaC and with an independent tool, and compares what each resolved.
    .DESCRIPTION
    Runs rac design facts with the rac of this repository's sources, then sysml2tools lint --strict-unresolved and
    sysml2tools export on the same .sysml files, and compares the facts that both can state: declarations, types,
    directions, multiplicities, imports, metadata, the ends of flows, allocations, satisfactions and verifications. Returns
    an object with the verdict of each tool, the number of facts compared, the facts that only one of them has, and what the
    tool cannot state. Throws when the verdicts differ, or when both accept the system and the facts differ, unless
    -PassThru is given.
    .PARAMETER Manifest
    The manifest of the workspace. Defaults to the Saga fixture, tests/RaC.Modeling.Tests/Fixtures/Saga/models/plans.yaml.
    Every .sysml file under its folder is given to the tool.
    .PARAMETER PassThru
    Return the comparison even when the tools disagree, instead of throwing.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Manifest,
        [string]$ToolVersion = $script:checkerVersion,
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release',
        [switch]$NoBuild,
        [switch]$PassThru
    )
    if (-not $Manifest) { $Manifest = [IO.Path]::Combine($WorkspaceRoot, 'tests', 'RaC.Modeling.Tests', 'Fixtures', 'Saga', 'models', 'plans.yaml') }
    $manifestPath = (Resolve-Path -LiteralPath $Manifest).ProviderPath
    $folder = Split-Path $manifestPath -Parent
    $files = @(Get-ChildItem -LiteralPath $folder -Recurse -File -Filter '*.sysml' | Sort-Object FullName | ForEach-Object FullName)
    if (-not $files.Count) { throw "There is no .sysml file under $folder." }

    $cli = [IO.Path]::Combine($WorkspaceRoot, 'src', 'RaC.Cli')
    if (-not $NoBuild) {
        $log = @(& dotnet build $cli -c $Configuration -f $Framework --nologo -v quiet 2>&1 | ForEach-Object { "$_" })
        if ($LASTEXITCODE -ne 0) { throw "dotnet build $cli failed:`n$($log -join "`n")" }
    }
    $rac = [IO.Path]::Combine($cli, 'bin', $Configuration, $Framework, 'rac.dll')
    $racErrors = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'interchange', 'rac.errors.txt')
    [void][IO.Directory]::CreateDirectory((Split-Path $racErrors -Parent))
    $racFacts = @(& dotnet $rac design facts $manifestPath 2> $racErrors | ForEach-Object { "$_" })
    $racValid = $LASTEXITCODE -eq 0
    $racDiagnostics = @(Get-Content -LiteralPath $racErrors)

    $checker = Install-SysmlChecker -WorkspaceRoot $WorkspaceRoot -Version $ToolVersion
    $lint = @(& $checker lint --strict-unresolved @files 2>&1 | ForEach-Object { "$_" })
    $toolValid = $LASTEXITCODE -eq 0
    $export = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'interchange', 'export.json')
    $exported = @(& $checker export --format json --output $export @files 2>&1 | ForEach-Object { "$_" })
    if (-not (Test-Path -LiteralPath $export -PathType Leaf)) { throw "sysml2tools export wrote nothing:`n$($exported -join "`n")" }
    $toolFacts = ConvertTo-SysmlFact -Export (Get-Content -LiteralPath $export -Raw | ConvertFrom-Json -AsHashtable -Depth 100)

    # Only what both tools can state is compared: the rest is listed, so that nobody takes it for checked.
    $flows = @($racFacts | Where-Object { $_ -match '^(flow|message|transition) ' } | ForEach-Object { ($_ -split ' ')[1] })
    $comparable = @(foreach ($fact in $racFacts) {
        # Inside a switch, $_ is the value that is switched on, so the fact keeps a name of its own.
        $parts = $fact -split ' '
        switch ($parts[0]) {
            'type' { if (-not $parts[2].StartsWith('~')) { $fact } }
            'flow' { $parts[0..3] -join ' ' }
            'message' { $parts[0..3] -join ' ' }
            'transition' { $parts[0..3] -join ' ' }
            'guard' { "guard $($parts[1]) $($parts[2..($parts.Count - 1)] -join '')" }
            'metadata' { if ($parts[1] -notin $flows) { $fact } }
            'specializes' { }
            'alias' { }
            default { $fact }
        }
    })
    $onlyRac = @($comparable | Where-Object { $_ -cnotin $toolFacts })
    $onlyTool = @($toolFacts | Where-Object { $_ -cnotin $comparable })
    $result = [pscustomobject]@{
        Manifest       = $manifestPath
        Tool           = "$script:checkerPackage $ToolVersion"
        RacValid       = $racValid
        ToolValid      = $toolValid
        # The facts of a system that both refuse are whatever each could still resolve: only the verdict is compared then.
        Agree          = $racValid -eq $toolValid -and (-not $racValid -or (-not $onlyRac.Count -and -not $onlyTool.Count))
        Compared       = @($comparable | Where-Object { $_ -cin $toolFacts }).Count
        OnlyRac        = $onlyRac
        OnlyTool       = $onlyTool
        NotCompared    = $script:notCompared
        RacDiagnostics = $racDiagnostics
        ToolOutput     = $lint
    }
    if (-not $result.Agree -and -not $PassThru) {
        $verdicts = "RaC says the system is $($racValid ? 'valid' : 'invalid'), and $($result.Tool) says it is $($toolValid ? 'valid' : 'invalid')."
        throw "The two readers disagree on $manifestPath. $verdicts`nOnly RaC:`n$($onlyRac -join "`n")`nOnly the tool:`n$($onlyTool -join "`n")`n$($racDiagnostics -join "`n")`n$($lint -join "`n")"
    }
    $result
}

Export-ModuleMember -Function 'Install-SysmlChecker', 'ConvertTo-SysmlFact', 'Test-ModelInterchange'
