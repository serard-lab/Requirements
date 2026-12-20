#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Invoke-RacDesign, Get-RacCli, Build-GeneratedWorkspace and Get-SourceDigest.
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'Test-DesignGeneration.psm1')) -ErrorAction Stop

function Edit-TextOnce {
    <#
    .SYNOPSIS
    Replaces a text that must be in a file exactly once, and keeps the line ends of the file.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$Old,
        [Parameter(Mandatory)][string]$New
    )
    $text = [IO.File]::ReadAllText($Path)
    $at = $text.IndexOf($Old, [StringComparison]::Ordinal)
    if ($at -lt 0 -or $text.IndexOf($Old, $at + 1, [StringComparison]::Ordinal) -ge 0) { throw "'$Old' is not exactly once in $Path." }
    if ($PSCmdlet.ShouldProcess($Path, "Replace '$Old'")) {
        [IO.File]::WriteAllText($Path, $text.Substring(0, $at) + $New + $text.Substring($at + $Old.Length), [Text.UTF8Encoding]::new($false))
    }
}

function Test-DesignInspection {
    <#
    .SYNOPSIS
    Changes the C# that was generated from the Saga system, builds it, and takes the changes back to the system.
    .DESCRIPTION
    Works on a copy of the Saga fixture of tests/RaC.Modeling.Tests, under .rac/design-inspection, with the rac of this
    repository's sources and the .NET SDK of this computer:
    1. The designs are accepted, and the C# of Orders is generated with the shared package that it imports.
       rac design inspect must find nothing to say about code that nobody changed.
    2. Someone changes the code: a public operation is added to the component class of Orders, and a field of a shared
       message changes its type. The workspaces are built, so that what is inspected is C# that compiles.
    3. rac design inspect --from csharp reads the sources. It must propose the operation as a refinement of Orders, and
       the type as an edit of the system text, and name Payments among those that the type concerns.
    4. rac design apply with the token of the review. The system text must differ by that one type, and every other
       file of the models must keep its bytes.
    5. The round trip must then be empty: inspect, derive and generate are clean, and no file of the code was rewritten.
    6. The designs are exported for another tool, and rac design inspect --from uml must find them unchanged.
    Returns one object with the findings, the files that were written and the problems. Throws when there is a problem,
    unless -PassThru is given.
    .PARAMETER Keep
    Leave the copy in place, to look at what was written. The object names its folder.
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
    $models = [IO.Path]::Combine($WorkspaceRoot, 'tests', 'RaC.Modeling.Tests', 'Fixtures', 'Saga', 'models')
    $rac = Get-RacCli -WorkspaceRoot $WorkspaceRoot -Framework $Framework -Configuration $Configuration -NoBuild:$NoBuild

    $run = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'design-inspection', [guid]::NewGuid().ToString('N'))
    $copy = [IO.Path]::Combine($run, 'workspace')
    $problems = [Collections.Generic.List[string]]::new()
    $packagesBefore = $env:NUGET_PACKAGES
    try {
        New-Item -ItemType Directory -Path $copy -Force | Out-Null
        Copy-Item -LiteralPath $models -Destination ([IO.Path]::Combine($copy, 'models')) -Recurse
        $manifest = [IO.Path]::Combine($copy, 'models', 'plans.yaml')
        $messages = [IO.Path]::Combine($copy, 'models', 'system', 'SagaMessages.sysml')
        $inspect = 'inspect', $manifest, '--from', 'csharp', '--plan', 'Orders'

        # 1. Accept the designs, generate the code, and inspect it as it was written.
        $derived = Invoke-RacDesign -Rac $rac -Arguments 'derive', $manifest -Expect 1
        $null = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifest, '--proposal', $derived.Answer.token
        $generate = 'generate', $manifest, '--plan', 'Orders', '--target', 'csharp'
        $preview = Invoke-RacDesign -Rac $rac -Arguments $generate -Expect 1
        $null = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifest, '--proposal', $preview.Answer.token
        $workspaces = @($preview.Answer.workspaces)
        $untouched = Invoke-RacDesign -Rac $rac -Arguments $inspect -Expect 0, 1, 2, 3
        if ($untouched.Answer.status -ne 'clean') { $problems.Add("rac design inspect says '$($untouched.Answer.status)' about code that nobody changed.") }

        # 2. Change the code, and build it.
        Edit-TextOnce -Path ([IO.Path]::Combine($copy, 'Orders.CSharp', 'Orders.CSharp', 'OrderCoordinator.cs')) -Old '    public bool PaymentRetry' `
            -New "    public bool CancelOrder(string orderId) => false;`n    public bool PaymentRetry"
        Edit-TextOnce -Path ([IO.Path]::Combine($copy, 'Contracts.CSharp', 'Contracts.CSharp', 'RequestPayment.cs')) -Old 'int Attempt' -New 'string Attempt'
        $env:NUGET_PACKAGES = [IO.Path]::Combine($run, 'nuget-packages')
        $build = Build-GeneratedWorkspace -Root $copy -Workspaces $workspaces
        if (-not $build.Built) { $problems.Add("dotnet build $($build.Solution) failed after the code was changed:`n$($build.Log -join "`n")") }
        $modelsBefore = Get-SourceDigest -Path ([IO.Path]::Combine($copy, 'models'))
        $messagesBefore = [IO.File]::ReadAllText($messages)
        $codeBefore = @{}
        foreach ($workspace in $workspaces) { $codeBefore[$workspace.directory] = Get-SourceDigest -Path ([IO.Path]::Combine($copy, $workspace.directory)) }

        # 3. Inspect: one proposal for the plan, one for the system.
        $inspection = Invoke-RacDesign -Rac $rac -Arguments $inspect -Expect 1
        $findings = @($inspection.Answer.findings)
        $shown = @($findings | ForEach-Object { "$($_.kind) $($_.subject) -> $($_.owner)" })
        $expected = 'proposal OrderCoordinator.CancelOrder -> models/design/Orders.design.uml', 'proposal RequestPayment.Attempt -> models/system/SagaMessages.sysml'
        if (Compare-Object ($shown | Sort-Object) ($expected | Sort-Object)) { $problems.Add("The inspection found '$($shown -join "', '")', not '$($expected -join "', '")'.") }
        $shared = $findings | Where-Object subject -EQ 'RequestPayment.Attempt'
        if ($shared -and -not (@($shared.impact) -match '^uses it: Payments \(.*php')) { $problems.Add("The change of RequestPayment.Attempt does not name Payments and PHP: $(@($shared.impact) -join '; ').") }
        if (-not $inspection.Answer.token) { $problems.Add('The inspection gives no token to apply.') }

        # 4. Apply what was reviewed.
        $written = @()
        if ($inspection.Answer.token) {
            $applied = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifest, '--proposal', $inspection.Answer.token -Expect 0, 1, 2, 3
            $written = @($applied.Answer.written | ForEach-Object { "$($_.action) $($_.path)" })
            if ($applied.ExitCode -ne 0) { $problems.Add("rac design apply exited with $($applied.ExitCode): $($applied.Answer.message)") }
        }
        $messagesAfter = [IO.File]::ReadAllText($messages)
        if ($messagesAfter -cne $messagesBefore.Replace("attribute attempt : Integer {`n            doc /* 1 for", "attribute attempt : String {`n            doc /* 1 for").Replace(
                "attribute attempt : Integer {`r`n            doc /* 1 for", "attribute attempt : String {`r`n            doc /* 1 for")) {
            $problems.Add('SagaMessages.sysml does not differ from what it was by the type of RequestPayment.attempt alone.')
        }
        $modelsAfter = Get-SourceDigest -Path ([IO.Path]::Combine($copy, 'models'))
        $moved = @($modelsAfter.Keys + $modelsBefore.Keys | Sort-Object -Unique | Where-Object { $modelsBefore[$_] -ne $modelsAfter[$_] })
        $allowed = 'baseline.json', 'design/Orders.design.uml', 'system/SagaMessages.sysml'
        if (Compare-Object $moved $allowed) { $problems.Add("The files of the models that changed are '$($moved -join "', '")', not '$($allowed -join "', '")'.") }

        # 5. The round trip is empty in both directions.
        foreach ($check in @{ Name = 'inspect'; Arguments = $inspect }, @{ Name = 'derive'; Arguments = 'derive', $manifest }, @{ Name = 'generate'; Arguments = $generate }) {
            $again = Invoke-RacDesign -Rac $rac -Arguments $check.Arguments -Expect 0, 1, 2, 3
            if ($again.Answer.status -ne 'clean') { $problems.Add("After the apply, rac design $($check.Name) says '$($again.Answer.status)', not 'clean'.") }
        }
        $rewritten = @(foreach ($workspace in $workspaces) {
                $now = Get-SourceDigest -Path ([IO.Path]::Combine($copy, $workspace.directory))
                foreach ($path in @($codeBefore[$workspace.directory].Keys) + @($now.Keys) | Sort-Object -Unique) {
                    # The record of what the code agrees with is the one file of a workspace that an inspection writes.
                    if ($path -ne '.rac-design.json' -and $codeBefore[$workspace.directory][$path] -ne $now[$path]) { "$($workspace.directory)/$path" }
                }
            })
        if ($rewritten.Count) { $problems.Add("The apply changed files of the code: $($rewritten -join ', ').") }

        # 6. The designs as another tool reads them, read back unchanged.
        $exported = [IO.Path]::Combine($run, 'exported')
        $null = Invoke-RacDesign -Rac $rac -Arguments 'derive', $manifest, '--out', $exported
        $uml = Invoke-RacDesign -Rac $rac -Arguments 'inspect', $manifest, '--from', 'uml', '--plan', 'Orders', '--in', $exported -Expect 0, 1, 2, 3
        if ($uml.Answer.status -ne 'clean') { $problems.Add("rac design inspect --from uml says '$($uml.Answer.status)' about an export that nobody changed.") }

        $result = [pscustomobject]@{
            Folder    = if ($Keep) { $copy } else { $null }
            Built     = $build.Built
            Findings  = $shown
            Impact    = @(if ($shared) { $shared.impact })
            Edits     = @($inspection.Answer.edits | ForEach-Object { "$($_.path)($($_.line),$($_.column)): $($_.before) -> $($_.after)" })
            Written   = $written
            Rewritten = $rewritten
            Problems  = @($problems)
        }
    }
    finally {
        $env:NUGET_PACKAGES = $packagesBefore
        if (-not $Keep) { Remove-Item -LiteralPath $run -Recurse -Force -ErrorAction SilentlyContinue }
    }
    if ($problems.Count -and -not $PassThru) { throw "The inspection of changed C# does not behave as the reverse direction must:`n$($problems -join "`n")" }
    $result
}

Export-ModuleMember -Function 'Edit-TextOnce', 'Test-DesignInspection'
