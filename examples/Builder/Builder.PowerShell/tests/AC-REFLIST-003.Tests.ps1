using module Builder
using module ./Probes/Objects.psm1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-REFLIST-003' -Tag 'AC-REFLIST-003' {
        $because = $Criteria['AC-REFLIST-003'].Failure
        $a = [Item]::new('a')
        $b = [Item]::new('b')
        $c = [Item]::new('c')
        $d = [Item]::new('d')
        $list = [Builder.PowerShell.ReferenceList[Item]]::new()
        $list.Add([Builder.PowerShell.Reference[Item]]::Resolved($a))
        $list.Add($b)
        $list.Insert(0, $c)
        Test-SameObject @($list.AsEnumerable()) @($c, $a, $b) | Should -BeTrue -Because $because
        $list[1] = $d
        Test-SameObject @($list.AsEnumerable()) @($c, $d, $b) | Should -BeTrue -Because $because
        $list.RemoveAt(0)
        ($list.Remove($b) -and -not $list.Remove($a)) | Should -BeTrue -Because $because
        Test-SameObject @($list.AsEnumerable()) @($d) | Should -BeTrue -Because $because
        $list.Clear()
        $list.Count | Should -Be 0 -Because $because
    }
}
