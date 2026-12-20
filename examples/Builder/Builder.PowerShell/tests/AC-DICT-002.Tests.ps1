using module Builder
using module ./Probes/Objects.psm1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-DICT-002' -Tag 'AC-DICT-002' {
        $because = $Criteria['AC-DICT-002'].Failure
        $dictionaryBuilder = [Builder.PowerShell.DictionaryBuilder[string, Item, ItemBuilder]]
        $direct = [Item]::new('direct')
        $builder = $dictionaryBuilder::new()
        [object]::ReferenceEquals($builder.With('value', $direct), $builder) | Should -BeTrue -Because $because
        [object]::ReferenceEquals($builder.With('configured', { param($item) $item.WithName('configured') }), $builder) | Should -BeTrue -Because $because
        [object]::ReferenceEquals($builder.With('builder', [ItemBuilder]::new().WithName('builder')), $builder) | Should -BeTrue -Because $because
        $built = Wait-Task $builder.BuildAsync([Builder.PowerShell.VisitedObjects]::new())
        ($built.Count -eq 3 -and [object]::ReferenceEquals($built['value'], $direct)) | Should -BeTrue -Because $because
        ($built['configured'].Name -ceq 'configured' -and $built['builder'].Name -ceq 'builder') | Should -BeTrue -Because $because
        $empty = Wait-Task ($dictionaryBuilder::new().BuildAsync([Builder.PowerShell.VisitedObjects]::new()))
        $empty.Count | Should -Be 0 -Because $because

        # The last entry of a key wins, whatever its kind.
        $entries = $dictionaryBuilder::new()
        $null = $entries.With('a', { param($item) $item.WithName('built') }).With('a', $direct)
        $null = $entries.With('b', $direct).With('b', { param($item) $item.WithName('built') })
        $null = $entries.With('c', $direct).With('c', [ItemBuilder]::new().WithName('builder'))
        $overridden = Wait-Task $entries.BuildAsync([Builder.PowerShell.VisitedObjects]::new())
        [object]::ReferenceEquals($overridden['a'], $direct) | Should -BeTrue -Because $because
        ($overridden['b'].Name -ceq 'built' -and $overridden['c'].Name -ceq 'builder') | Should -BeTrue -Because $because
    }
}
