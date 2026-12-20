using module Builder
using module ./Probes/Objects.psm1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-DICT-004' -Tag 'AC-DICT-004' {
        $because = $Criteria['AC-DICT-004'].Failure
        $entries = [Builder.PowerShell.DictionaryBuilder[string, Item, ItemBuilder]]::new().With('a', { param($item) $item.Invalid() })
        $thrown = Get-Thrown ([InvalidOperationException]) { Wait-Task $entries.BuildAsync([Builder.PowerShell.VisitedObjects]::new()) }
        # Exactly this type: PowerShell's own errors derive from it too.
        $thrown | Should -BeOfType ([InvalidOperationException]) -Because $because
        $thrown.GetType() | Should -Be ([InvalidOperationException]) -Because $because
    }
}
