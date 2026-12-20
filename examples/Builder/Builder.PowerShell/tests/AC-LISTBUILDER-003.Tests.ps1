using module Builder
using module ./Probes/Objects.psm1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-LISTBUILDER-003' -Tag 'AC-LISTBUILDER-003' {
        $because = $Criteria['AC-LISTBUILDER-003'].Failure
        $items = [Builder.PowerShell.ListBuilder[Item, ItemBuilder]]::new().Add({ param($item) $item.Invalid() })
        $thrown = Get-Thrown ([InvalidOperationException]) { Wait-Task $items.BuildAsync([Builder.PowerShell.VisitedObjects]::new()) }
        # Exactly this type: PowerShell's own errors derive from it too.
        $thrown | Should -BeOfType ([InvalidOperationException]) -Because $because
        $thrown.GetType() | Should -Be ([InvalidOperationException]) -Because $because
    }
}
