using module Builder
using module ./Probes/Objects.psm1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-DICT-003' -Tag 'AC-DICT-003' {
        $because = $Criteria['AC-DICT-003'].Failure
        $dictionaryBuilder = [Builder.PowerShell.DictionaryBuilder[string, Item, ItemBuilder]]
        $shared = [ItemBuilder]::new().WithName('shared')
        $entries = $dictionaryBuilder::new().With('a', $shared).With('b', $shared)
        $built = Wait-Task $entries.BuildAsync([Builder.PowerShell.VisitedObjects]::new())
        ([object]::ReferenceEquals($built['a'], $built['b']) -and $shared.Instantiations -eq 1) | Should -BeTrue -Because $because
        # The value builders see the visited objects of the parent: one that the parent visited is not built again.
        $visited = [Builder.PowerShell.VisitedObjects]::new()
        $pending = [ItemBuilder]::new()
        $null = $visited.IsVisited($pending, $pending)
        $unbuilt = $dictionaryBuilder::new().With('a', $pending)
        Get-Thrown ([Builder.PowerShell.ReferenceNotResolvedException]) { Wait-Task $unbuilt.BuildAsync($visited) } |
            Should -BeOfType ([Builder.PowerShell.ReferenceNotResolvedException]) -Because $because
    }
}
