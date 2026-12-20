using module Builder
using module ./Probes/Objects.psm1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-REFLIST-002' -Tag 'AC-REFLIST-002' {
        $because = $Criteria['AC-REFLIST-002'].Failure
        $reference = [Builder.PowerShell.Reference[Item]]
        $referenceList = [Builder.PowerShell.ReferenceList[Item]]
        $ab = [Item]::new('ab')
        $unresolvedSibling = [Item]::new('ab')
        $abc = [Item]::new('abc')
        $unresolved = $reference::Unresolved()
        $first = $reference::Resolved($ab)
        $list = $referenceList::new([Builder.PowerShell.Reference[Item][]] @($first, $unresolved, $reference::Resolved($abc)))
        # The callbacks are script blocks, which C# takes as the Func of each method.
        $list.Any() | Should -BeTrue -Because $because
        ($list.Any({ param($item) $item.Name -ceq 'abc' }) -and -not $list.Any({ param($item) $item.Name -ceq 'x' })) | Should -BeTrue -Because $because
        $referenceList::new().Any() | Should -BeFalse -Because $because
        $referenceList::new([Builder.PowerShell.Reference[Item][]] @($unresolved)).Any() | Should -BeFalse -Because $because
        # All is false as soon as one reference is unresolved, and true for an empty list.
        $list.All({ param($item) $item.Name.Length -ge 2 }) | Should -BeFalse -Because $because
        $referenceList::new().All({ $false }) | Should -BeTrue -Because $because
        $resolved = $referenceList::new([Builder.PowerShell.Reference[Item][]] @($first, $reference::Resolved($abc)))
        $resolved.All({ param($item) $item.Name.Length -ge 2 }) | Should -BeTrue -Because $because
        Test-SameObject @($list.Where({ param($item) $item.Name.Length -gt 2 })) @($abc) | Should -BeTrue -Because $because
        # PowerShell takes the type argument of a generic method as a literal.
        Test-SameSequence @($list.Select[int]({ param($item) $item.Name.Length })) @(2, 3) | Should -BeTrue -Because $because
        # Items are found by identity: an equal item is another item.
        ($list.Contains($ab) -and -not $list.Contains($unresolvedSibling)) | Should -BeTrue -Because $because
        ($list.Contains($first) -and -not $list.Contains($reference::Resolved($ab))) | Should -BeTrue -Because $because
        # An index counts the unresolved references too.
        $list.IndexOf($abc) | Should -Be 2 -Because $because
        (Get-Thrown ([InvalidOperationException]) { $list.IndexOf($unresolvedSibling) }).Message | Should -BeExactly 'Item not found' -Because $because
    }
}
