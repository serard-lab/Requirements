#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Invoke-RacDesign, Get-RacCli and Get-SourceDigest.
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'Test-DesignGeneration.psm1')) -ErrorAction Stop

$script:ReqifNamespace = 'http://www.omg.org/spec/ReqIF/20110401/reqif.xsd'

function Invoke-RacReqif {
    <#
    .SYNOPSIS
    Runs one rac reqif command with --json, and returns what it printed with its exit code.
    .DESCRIPTION
    The exit codes are those of rac design: 0 clean, 1 pending changes, 2 invalid inputs, 3 conflicts. Throws when the
    code is not one of -Expect, with everything that the command wrote.
    .PARAMETER Rac
    The rac.dll to run.
    .PARAMETER Arguments
    The arguments after rac reqif, without --json.
    .PARAMETER Expect
    The exit codes that the caller is ready for.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Rac,
        [Parameter(Mandatory)][string[]]$Arguments,
        [int[]]$Expect = @(0)
    )
    $errors = [Collections.Generic.List[string]]::new()
    $lines = @(& dotnet $Rac reqif @Arguments --json 2>&1 | ForEach-Object { if ($_ -is [Management.Automation.ErrorRecord]) { $errors.Add("$_") } else { "$_" } })
    $code = $LASTEXITCODE
    if ($code -notin $Expect) { throw "rac reqif $($Arguments -join ' ') exited with $code, not with $($Expect -join ' or '):`n$($lines -join "`n")`n$($errors -join "`n")" }
    [pscustomobject]@{ ExitCode = $code; Answer = ($lines -join "`n" | ConvertFrom-Json) }
}

function Copy-SpecificationBuild {
    <#
    .SYNOPSIS
    Copies the sources of a built specification project, with its rac.inputs manifest pointed at the copy.
    .DESCRIPTION
    rac reads a specification from the sources that the manifest of its last build names, with the references of that
    build. The copy keeps the references, which are only read, and takes the sources, the generated files and the project
    file path along, so that what rac writes goes to the copy and never to the project.
    .PARAMETER Project
    The folder of the project, such as examples/Saga/Saga.Rac, under the workspace root.
    .PARAMETER Destination
    The root of the copy. The project keeps its relative path under it.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Project,
        [Parameter(Mandatory)][string]$Destination,
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release'
    )
    $source = [IO.Path]::GetFullPath([IO.Path]::Combine($WorkspaceRoot, $Project))
    $target = [IO.Path]::GetFullPath([IO.Path]::Combine($Destination, $Project))
    $manifest = [IO.Path]::Combine($source, 'obj', $Configuration, $Framework, 'rac.inputs')
    if (-not (Test-Path -LiteralPath $manifest)) { throw "There is no build of $Project for $Configuration $Framework. Build it first: dotnet build $Project -c $Configuration -f $Framework." }
    if (-not $PSCmdlet.ShouldProcess($target, "Copy the sources of $Project")) { return $target }
    $lines = foreach ($line in [IO.File]::ReadAllLines($manifest)) {
        if ($line -match '^(S\|[0-9A-F]+\||[NPO]\|)(.*)$' -and $Matches[2].StartsWith($source, [StringComparison]::OrdinalIgnoreCase)) {
            $copied = $target + $Matches[2].Substring($source.Length)
            if ($line.StartsWith('S|')) {
                New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($copied)) -Force | Out-Null
                Copy-Item -LiteralPath $Matches[2] -Destination $copied
            }
            $Matches[1] + $copied
        }
        else { $line }
    }
    $copiedManifest = [IO.Path]::Combine($target, 'obj', $Configuration, $Framework, 'rac.inputs')
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($copiedManifest)) -Force | Out-Null
    [IO.File]::WriteAllLines($copiedManifest, [string[]]$lines)
    $target
}

function Get-ReqifValue {
    <#
    .SYNOPSIS
    Returns the value of an attribute of the object that a ForeignID names in a ReqIF file, as a tool shows it.
    .DESCRIPTION
    Read with System.Xml alone: definitions by their LONG-NAME, an enumeration by the LONG-NAME of its literal, XHTML as its
    text with its white space as single spaces. Returns $null when the object has no value for the attribute.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][xml]$Xml,
        [Parameter(Mandatory)][string]$ForeignId,
        [Parameter(Mandatory)][string]$Attribute
    )
    $ns = [Xml.XmlNamespaceManager]::new($Xml.NameTable)
    $ns.AddNamespace('r', $script:ReqifNamespace)
    $definitions = @{}
    foreach ($definition in $Xml.SelectNodes("//r:SPEC-ATTRIBUTES/*", $ns)) { $definitions[$definition.GetAttribute('IDENTIFIER')] = $definition.GetAttribute('LONG-NAME') }
    $literals = @{}
    foreach ($literal in $Xml.SelectNodes('//r:ENUM-VALUE', $ns)) { $literals[$literal.GetAttribute('IDENTIFIER')] = $literal.GetAttribute('LONG-NAME') }
    foreach ($object in $Xml.SelectNodes('//r:SPEC-OBJECT', $ns)) {
        $values = @($object.SelectNodes('r:VALUES/*', $ns))
        $named = { param($value) $definitions[$value.SelectSingleNode('r:DEFINITION/*', $ns).InnerText.Trim()] }
        if (-not ($values | Where-Object { (& $named $_) -eq 'ReqIF.ForeignID' -and $_.GetAttribute('THE-VALUE') -eq $ForeignId })) { continue }
        $value = $values | Where-Object { (& $named $_) -eq $Attribute } | Select-Object -First 1
        if (-not $value) { return $null }
        switch ($value.LocalName) {
            'ATTRIBUTE-VALUE-ENUMERATION' { return (@($value.SelectNodes('r:VALUES/r:ENUM-VALUE-REF', $ns)) | ForEach-Object { $literals[$_.InnerText.Trim()] }) -join ' ' }
            'ATTRIBUTE-VALUE-XHTML' { return ($value.SelectSingleNode('r:THE-VALUE', $ns).InnerText -replace '\s+', ' ').Trim() }
            default { return $value.GetAttribute('THE-VALUE') }
        }
    }
    throw "The file has no object with the ForeignID $ForeignId."
}

function Edit-ReqifAsTool {
    <#
    .SYNOPSIS
    Changes a ReqIF file as a requirements tool does when it saves it: a new text and a new priority for one requirement,
    and a new identifier for every element.
    .DESCRIPTION
    The identifiers of a ReqIF file belong to the tool that saves it, and RaC must find its objects by their ForeignID
    and its definitions by their LONG-NAME all the same. Every IDENTIFIER and every reference to one is given a new value.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$ForeignId,
        [Parameter(Mandatory)][string]$Text,
        [Parameter(Mandatory)][string]$Priority
    )
    $xml = [xml]::new()
    $xml.PreserveWhitespace = $true
    $xml.Load($Path)
    $ns = [Xml.XmlNamespaceManager]::new($xml.NameTable)
    $ns.AddNamespace('r', $script:ReqifNamespace)
    $definitions = @{}
    foreach ($definition in $xml.SelectNodes("//r:SPEC-ATTRIBUTES/*", $ns)) { $definitions[$definition.GetAttribute('LONG-NAME') + '@' + $definition.ParentNode.ParentNode.GetAttribute('IDENTIFIER')] = $definition }
    $object = @($xml.SelectNodes('//r:SPEC-OBJECT', $ns)) | Where-Object {
        @($_.SelectNodes('r:VALUES/r:ATTRIBUTE-VALUE-STRING', $ns)) | Where-Object { $_.GetAttribute('THE-VALUE') -eq $ForeignId }
    } | Select-Object -First 1
    if (-not $object) { throw "$Path has no object with the ForeignID $ForeignId." }
    $type = $object.SelectSingleNode('r:TYPE/*', $ns).InnerText.Trim()
    $textDefinition = $definitions["ReqIF.Text@$type"].GetAttribute('IDENTIFIER')
    $priorityDefinition = $definitions["RaC.Priority@$type"]
    foreach ($value in $object.SelectNodes('r:VALUES/*', $ns)) {
        $definition = $value.SelectSingleNode('r:DEFINITION/*', $ns).InnerText.Trim()
        if ($definition -eq $textDefinition) { $value.SelectSingleNode('r:THE-VALUE/*', $ns).InnerText = $Text }
        if ($definition -eq $priorityDefinition.GetAttribute('IDENTIFIER')) {
            $datatype = $priorityDefinition.SelectSingleNode('r:TYPE/*', $ns).InnerText.Trim()
            $literal = $xml.SelectSingleNode("//r:DATATYPE-DEFINITION-ENUMERATION[@IDENTIFIER='$datatype']//r:ENUM-VALUE[@LONG-NAME='$Priority']", $ns)
            if (-not $literal) { throw "$Path has no priority '$Priority'." }
            $value.SelectSingleNode('r:VALUES/r:ENUM-VALUE-REF', $ns).InnerText = $literal.GetAttribute('IDENTIFIER')
        }
    }
    # New identifiers, everywhere they are named: as an IDENTIFIER, and as the text of a reference.
    $renamed = @{}
    foreach ($element in $xml.SelectNodes('//*[@IDENTIFIER]')) {
        $renamed[$element.GetAttribute('IDENTIFIER')] = '_' + [guid]::NewGuid().ToString('N')
        $element.SetAttribute('IDENTIFIER', $renamed[$element.GetAttribute('IDENTIFIER')])
    }
    foreach ($reference in $xml.SelectNodes("//*[substring(local-name(), string-length(local-name()) - 3) = '-REF']")) {
        $key = $reference.InnerText.Trim()
        if ($renamed.ContainsKey($key)) { $reference.InnerText = $renamed[$key] }
    }
    if ($PSCmdlet.ShouldProcess($Path, "Change $ForeignId and give every element a new identifier")) { $xml.Save($Path) }
}

function Compare-TextLine {
    <#
    .SYNOPSIS
    Returns the lines that a change of a text removed and added, with their line ends, by the longest common subsequence.
    .DESCRIPTION
    A removed line has its number in the text before and no After; an added line has its number in the text after and no
    Before. The lines are compared with their line ends, so that a line whose line end changed is removed and added.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][AllowEmptyString()][string]$Before,
        [Parameter(Mandatory)][AllowEmptyString()][string]$After
    )
    $old = [string[]]($Before -split '(?<=\n)')
    $new = [string[]]($After -split '(?<=\n)')
    # The length of the longest common subsequence of the lines from each pair of positions to the end.
    $common = [int[,]]::new($old.Count + 1, $new.Count + 1)
    for ($i = $old.Count - 1; $i -ge 0; $i--) {
        for ($j = $new.Count - 1; $j -ge 0; $j--) {
            $common[$i, $j] = if ($old[$i] -ceq $new[$j]) { $common[($i + 1), ($j + 1)] + 1 } else { [Math]::Max($common[($i + 1), $j], $common[$i, ($j + 1)]) }
        }
    }
    $i = 0
    $j = 0
    @(while ($i -lt $old.Count -or $j -lt $new.Count) {
            if ($i -lt $old.Count -and $j -lt $new.Count -and $old[$i] -ceq $new[$j]) { $i++; $j++ }
            elseif ($j -lt $new.Count -and ($i -ge $old.Count -or $common[$i, ($j + 1)] -ge $common[($i + 1), $j])) { [pscustomobject]@{ Line = $j + 1; Before = $null; After = $new[$j] }; $j++ }
            else { [pscustomobject]@{ Line = $i + 1; Before = $old[$i]; After = $null }; $i++ }
        })
}

function Test-ReqifExchange {
    <#
    .SYNOPSIS
    Exports the requirements of Saga as ReqIF from both of its paths, changes them as a requirements tool does, and takes
    the changes back to the system text and to the C# specification.
    .DESCRIPTION
    Works on copies under .rac/reqif-exchange, with the rac of this repository's sources:
    1. The SysML path: the Saga fixture of tests/RaC.Modeling.Tests is accepted, and rac design export --reqif writes it.
       The C# path: a copy of the last build of examples/Saga/Saga.Rac, and rac reqif export --spec SAGA writes it.
    2. Both files must agree on SAGA:REQ-006: its ForeignID, text, kind, level and priority.
    3. Each file is changed as a tool saves it: a new text and a new priority for SAGA:REQ-006, and a new identifier for
       every element of the file.
    4. rac design inspect --from reqif and rac reqif inspect must propose those two changes and nothing else.
    5. The proposals are applied. The doc and the metadata of REQ-006 are the only lines of the system text that change,
       its statement and its classification the only lines of the C#, with their line ends.
    6. A second inspection of each file must be clean.
    Returns one object with the findings, the changed lines and the problems. Throws when there is a problem, unless
    -PassThru is given.
    .PARAMETER Keep
    Leave the copies in place, to look at what was written. The object names their folder.
    .PARAMETER PassThru
    Return the object even when there is a problem, instead of throwing.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release',
        [switch]$NoBuild,
        [switch]$Keep,
        [switch]$PassThru
    )
    $id = 'SAGA:REQ-006'
    $asOf = '2026-12-20T09:30:00Z'
    $newText = 'Where payment retry is enabled, the system shall retry a rejected payment once before it treats the rejection as final.'
    $newPriority = 'Should'
    $rac = Get-RacCli -WorkspaceRoot $WorkspaceRoot -Framework $Framework -Configuration $Configuration -NoBuild:$NoBuild
    $run = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'reqif-exchange', [guid]::NewGuid().ToString('N'))
    $problems = [Collections.Generic.List[string]]::new()
    try {
        # 1. Both paths, exported.
        $system = [IO.Path]::Combine($run, 'system')
        New-Item -ItemType Directory -Path $system -Force | Out-Null
        Copy-Item -LiteralPath ([IO.Path]::Combine($WorkspaceRoot, 'tests', 'RaC.Modeling.Tests', 'Fixtures', 'Saga', 'models')) -Destination ([IO.Path]::Combine($system, 'models')) -Recurse
        $manifest = [IO.Path]::Combine($system, 'models', 'plans.yaml')
        $sysml = [IO.Path]::Combine($system, 'models', 'system', 'Saga.sysml')
        $derived = Invoke-RacDesign -Rac $rac -Arguments 'derive', $manifest -Expect 1
        $null = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifest, '--proposal', $derived.Answer.token
        $systemFile = [IO.Path]::Combine($run, 'system.reqif')
        $null = Invoke-RacDesign -Rac $rac -Arguments 'export', $manifest, '--reqif', $systemFile, '--as-of', $asOf

        $csharp = [IO.Path]::Combine($run, 'csharp')
        $project = Copy-SpecificationBuild -WorkspaceRoot $WorkspaceRoot -Project 'examples/Saga/Saga.Rac' -Destination $csharp -Framework $Framework -Configuration $Configuration
        $requirements = [IO.Path]::Combine($project, 'Saga.Requirements.cs')
        $csharpFile = [IO.Path]::Combine($run, 'csharp.reqif')
        $options = '--workspace', $csharp, '--spec', 'SAGA', '--framework', $Framework, '--configuration', $Configuration
        $null = Invoke-RacReqif -Rac $rac -Arguments (@('export') + $options + @('--out', $csharpFile, '--as-of', $asOf))

        # 2. The same requirement, from both paths.
        $agreement = foreach ($attribute in 'ReqIF.ForeignID', 'ReqIF.Text', 'RaC.Kind', 'RaC.Level', 'RaC.Priority') {
            $fromSystem = Get-ReqifValue -Xml ([xml][IO.File]::ReadAllText($systemFile)) -ForeignId $id -Attribute $attribute
            $fromCode = Get-ReqifValue -Xml ([xml][IO.File]::ReadAllText($csharpFile)) -ForeignId $id -Attribute $attribute
            if ($fromSystem -cne $fromCode) { $problems.Add("$id has $attribute '$fromSystem' from the system and '$fromCode' from the C# specification.") }
            "$attribute=$fromSystem"
        }

        # 3. The tool saves both files.
        Edit-ReqifAsTool -Path $systemFile -ForeignId $id -Text $newText -Priority $newPriority
        Edit-ReqifAsTool -Path $csharpFile -ForeignId $id -Text $newText -Priority $newPriority

        # 4. What each inspection proposes.
        $systemBefore = [IO.File]::ReadAllText($sysml)
        $csharpBefore = [IO.File]::ReadAllText($requirements)
        $modelsBefore = Get-SourceDigest -Path ([IO.Path]::Combine($system, 'models'))
        $systemInspection = Invoke-RacDesign -Rac $rac -Arguments 'inspect', $manifest, '--from', 'reqif', '--in', $systemFile -Expect 0, 1, 2, 3
        $csharpInspection = Invoke-RacReqif -Rac $rac -Arguments (@('inspect') + $options + @('--in', $csharpFile)) -Expect 0, 1, 2, 3
        $findings = @(
            @($systemInspection.Answer.findings) | ForEach-Object { "system: $($_.kind) $($_.subject)" }
            @($csharpInspection.Answer.findings) | ForEach-Object { "csharp: $($_.kind) $($_.subject)" })
        foreach ($inspection in @{ Name = 'rac design inspect --from reqif'; Answer = $systemInspection.Answer }, @{ Name = 'rac reqif inspect'; Answer = $csharpInspection.Answer }) {
            $kinds = @($inspection.Answer.findings | ForEach-Object kind | Sort-Object -Unique)
            if ($inspection.Answer.status -ne 'pending' -or -not $inspection.Answer.token -or $kinds -ne @('proposal')) {
                $problems.Add("$($inspection.Name) says '$($inspection.Answer.status)', with the findings '$(@($inspection.Answer.findings | ForEach-Object { "$($_.kind) $($_.subject): $($_.message)" }) -join "', '")'.")
            }
        }
        $expected = "csharp: proposal $id.priority", "csharp: proposal $id.text"
        if (Compare-Object @($findings -like 'csharp:*' | Sort-Object) $expected) { $problems.Add("rac reqif inspect found '$(@($findings -like 'csharp:*') -join "', '")', not '$($expected -join "', '")'.") }

        # 5. Apply what was reviewed, and look at what changed.
        if ($systemInspection.Answer.token) {
            $applied = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifest, '--proposal', $systemInspection.Answer.token, '--in', $systemFile -Expect 0, 1, 2, 3
            if ($applied.ExitCode -ne 0) { $problems.Add("rac design apply exited with $($applied.ExitCode): $($applied.Answer.message)") }
        }
        if ($csharpInspection.Answer.token) {
            $applied = Invoke-RacReqif -Rac $rac -Arguments (@('apply') + $options + @('--in', $csharpFile, '--proposal', $csharpInspection.Answer.token)) -Expect 0, 1, 2, 3
            if ($applied.ExitCode -ne 0) { $problems.Add("rac reqif apply exited with $($applied.ExitCode): $($applied.Answer.message)") }
        }
        $modelsAfter = Get-SourceDigest -Path ([IO.Path]::Combine($system, 'models'))
        $moved = @($modelsAfter.Keys + $modelsBefore.Keys | Sort-Object -Unique | Where-Object { $modelsBefore[$_] -ne $modelsAfter[$_] })
        $allowed = '.rac-reqif.json', 'baseline.json', 'system/Saga.sysml'
        if (Compare-Object $moved $allowed) { $problems.Add("The files of the models that changed are '$($moved -join "', '")', not '$($allowed -join "', '")'.") }

        # The C#: the statement and the classification of REQ-006, each replaced on its line, with its line end.
        $csharpLines = @(Compare-TextLine -Before $csharpBefore -After ([IO.File]::ReadAllText($requirements)))
        $expectedLines = @($csharpLines | Where-Object { $null -ne $_.Before } | ForEach-Object {
                $_.Before.Replace('"Where payment retry is enabled, the system shall retry once before treating rejection as final."', '"' + $newText + '"').Replace(
                    'new(Level.Software, Priority.Could)', "new(Level.Software, Priority.$newPriority)")
            })
        $addedLines = @($csharpLines | Where-Object { $null -ne $_.After } | ForEach-Object After)
        if ($csharpLines.Count -ne 4 -or ($expectedLines -join '') -cne ($addedLines -join '')) {
            $problems.Add("The lines of Saga.Requirements.cs that changed are not the statement and the classification of REQ-006 alone: $(@($csharpLines | ForEach-Object { "$($_.Line): $("$($_.Before)$($_.After)".Trim())" }) -join ' | ')")
        }
        # The system text: the doc and the metadata of REQ-006, and nothing else. The doc may take one more line.
        $systemLines = @(Compare-TextLine -Before $systemBefore -After ([IO.File]::ReadAllText($sysml)))
        $removed = @($systemLines | Where-Object { $null -ne $_.Before } | ForEach-Object Before)
        $added = (@($systemLines | Where-Object { $null -ne $_.After } | ForEach-Object After) -join ' ') -replace '\s+\*?\s*', ' '
        $lineEnd = if ($systemBefore.Contains("`r`n")) { "`r`n" } else { "`n" }
        if (-not $systemLines.Count -or ($removed | Where-Object { $_ -notmatch 'retry once before treating rejection as final|priority = Priority::Could' }) -or
            $added -notmatch [regex]::Escape("priority = Priority::$newPriority") -or $added -notmatch [regex]::Escape($newText.Replace('. ', ' ').TrimEnd('.')) -or
            ($systemLines | Where-Object { $null -ne $_.After -and -not $_.After.EndsWith($lineEnd) })) {
            $problems.Add("The lines of Saga.sysml that changed are not the doc and the metadata of REQ-006 alone: $(@($systemLines | ForEach-Object { "$($_.Line): $("$($_.Before)$($_.After)".Trim())" }) -join ' | ')")
        }

        # 6. Nothing left to say.
        $systemAgain = Invoke-RacDesign -Rac $rac -Arguments 'inspect', $manifest, '--from', 'reqif', '--in', $systemFile -Expect 0, 1, 2, 3
        if ($systemAgain.Answer.status -ne 'clean') { $problems.Add("After the apply, rac design inspect --from reqif says '$($systemAgain.Answer.status)', not 'clean'.") }
        $csharpAgain = Invoke-RacReqif -Rac $rac -Arguments (@('inspect') + $options + @('--in', $csharpFile)) -Expect 0, 1, 2, 3
        if ($csharpAgain.Answer.status -ne 'clean') { $problems.Add("After the apply, rac reqif inspect says '$($csharpAgain.Answer.status)', not 'clean'.") }

        $result = [pscustomobject]@{
            Folder    = if ($Keep) { $run } else { $null }
            Agreement = @($agreement)
            Findings  = $findings
            Edits     = @($csharpInspection.Answer.edits | ForEach-Object { "$($_.path)($($_.line),$($_.column)): $($_.before) -> $($_.after)" })
            Changed   = @(@($systemLines | Where-Object { $null -ne $_.After } | ForEach-Object { "Saga.sysml($($_.Line)): $($_.After.Trim())" }) +
                @($csharpLines | Where-Object { $null -ne $_.After } | ForEach-Object { "Saga.Requirements.cs($($_.Line)): $($_.After.Trim())" }))
            Problems  = @($problems)
        }
    }
    finally {
        if (-not $Keep) { Remove-Item -LiteralPath $run -Recurse -Force -ErrorAction SilentlyContinue }
    }
    if ($problems.Count -and -not $PassThru) { throw "The ReqIF exchange does not behave as it must:`n$($problems -join "`n")" }
    $result
}

Export-ModuleMember -Function 'Invoke-RacReqif', 'Copy-SpecificationBuild', 'Get-ReqifValue', 'Edit-ReqifAsTool', 'Compare-TextLine', 'Test-ReqifExchange'
