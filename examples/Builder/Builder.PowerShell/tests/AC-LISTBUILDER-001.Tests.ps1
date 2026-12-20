using module Builder
using module ./Probes/Objects.psm1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-LISTBUILDER-001' -Tag 'AC-LISTBUILDER-001' {
        $because = $Criteria['AC-LISTBUILDER-001'].Failure
        $listBuilder = [Builder.PowerShell.ListBuilder[Item, ItemBuilder]]
        $a = [Item]::new('a')
        $b = [Item]::new('b')
        $builder = $listBuilder::new()
        [object]::ReferenceEquals($builder.Add({ param($item) $item.WithName('c') }), $builder) | Should -BeTrue -Because $because
        [object]::ReferenceEquals($builder.Add($a), $builder) | Should -BeTrue -Because $because
        [object]::ReferenceEquals($builder.Add([ItemBuilder]::new().WithName('d')), $builder) | Should -BeTrue -Because $because
        $null = $builder.Add($b)
        $built = Wait-Task $builder.BuildAsync([Builder.PowerShell.VisitedObjects]::new())
        Test-SameSequence @($built | ForEach-Object Name) @('a', 'b', 'c', 'd') | Should -BeTrue -Because $because
        ([object]::ReferenceEquals($built[0], $a) -and [object]::ReferenceEquals($built[1], $b)) | Should -BeTrue -Because $because
        $empty = Wait-Task ($listBuilder::new().BuildAsync([Builder.PowerShell.VisitedObjects]::new()))
        $empty.Count | Should -Be 0 -Because $because
    }
}
