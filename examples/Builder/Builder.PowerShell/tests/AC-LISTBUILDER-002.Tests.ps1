using module Builder
using module ./Probes/Objects.psm1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-LISTBUILDER-002' -Tag 'AC-LISTBUILDER-002' {
        $because = $Criteria['AC-LISTBUILDER-002'].Failure
        $listBuilder = [Builder.PowerShell.ListBuilder[Item, ItemBuilder]]
        $shared = [ItemBuilder]::new().WithName('shared')
        $items = $listBuilder::new().Add($shared).Add($shared)
        $built = Wait-Task $items.BuildAsync([Builder.PowerShell.VisitedObjects]::new())
        ($built.Count -eq 2 -and [object]::ReferenceEquals($built[0], $built[1]) -and $shared.Instantiations -eq 1) | Should -BeTrue -Because $because
        # The item builders see the visited objects of the parent: one that the parent visited is not built again.
        $visited = [Builder.PowerShell.VisitedObjects]::new()
        $pending = [ItemBuilder]::new()
        $null = $visited.IsVisited($pending, $pending)
        $unbuilt = $listBuilder::new().Add($pending)
        Get-Thrown ([Builder.PowerShell.ReferenceNotResolvedException]) { Wait-Task $unbuilt.BuildAsync($visited) } |
            Should -BeOfType ([Builder.PowerShell.ReferenceNotResolvedException]) -Because $because
    }
}
