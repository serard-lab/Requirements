using module Builder
using module ./Probes/Objects.psm1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GRAPH-003' -Tag 'AC-GRAPH-003' {
        $because = $Criteria['AC-GRAPH-003'].Failure
        $visited = [Builder.PowerShell.VisitedObjects]::new()
        $builder = [ProbeBuilder]::new()
        (-not $visited.IsVisited($null, $builder) -and -not $visited.IsVisited($null, $builder)) | Should -BeTrue -Because $because
        $first = [Builder.PowerShell.MemberName]::new('Name', [Item])
        $equal = [Builder.PowerShell.MemberName]::new('Name', [Item])
        # Two equal member names are two objects: the visited objects tell them apart.
        ($first -eq $equal -and -not [object]::ReferenceEquals($first, $equal)) | Should -BeTrue -Because $because
        (-not $visited.IsVisited($first, $builder) -and $visited.IsVisited($first, $builder)) | Should -BeTrue -Because $because
        (-not $visited.IsVisited($equal, $builder) -and $visited.IsVisited($equal, $builder)) | Should -BeTrue -Because $because
    }
}
