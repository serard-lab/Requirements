using module Builder

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-REFLIST-001' -Tag 'AC-REFLIST-001' {
        $because = $Criteria['AC-REFLIST-001'].Failure
        $reference = [Builder.PowerShell.Reference[string]]
        $list = [Builder.PowerShell.ReferenceList[string]]::new([Builder.PowerShell.Reference[string][]] @(
                $reference::Resolved('a'), $reference::Unresolved(), $reference::Resolved('b')))
        ($list.Count -eq 3 -and -not $list.IsReadOnly) | Should -BeTrue -Because $because
        Test-SameSequence @($list.AsEnumerable()) @('a', 'b') | Should -BeTrue -Because $because
        Test-SameSequence @($list.Queryable) @('a', 'b') | Should -BeTrue -Because $because
        $enumerated = [System.Collections.Generic.List[string]]::new()
        foreach ($item in $list) { $enumerated.Add($item) }
        Test-SameSequence $enumerated.ToArray() @('a', 'b') | Should -BeTrue -Because $because
        $copy = [string[]]::new(4)
        $list.CopyTo($copy, 1)
        Test-SameSequence $copy @($null, 'a', 'b', $null) | Should -BeTrue -Because $because
        ($list.ElementAt(0) -ceq 'a' -and $list[2] -ceq 'b') | Should -BeTrue -Because $because
        Get-Thrown ([Builder.PowerShell.ReferenceNotResolvedException]) { $list.ElementAt(1) } |
            Should -BeOfType ([Builder.PowerShell.ReferenceNotResolvedException]) -Because $because
        # PowerShell's index gives nothing when the indexer throws: the test calls the indexer itself.
        Get-Thrown ([Builder.PowerShell.ReferenceNotResolvedException]) { $list.get_Item(1) } |
            Should -BeOfType ([Builder.PowerShell.ReferenceNotResolvedException]) -Because $because
        @([Builder.PowerShell.ReferenceList[string]]::new().AsEnumerable()).Count | Should -Be 0 -Because $because
    }
}
