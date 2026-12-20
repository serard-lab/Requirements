using module Builder
using module ./Probes/Objects.psm1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-BUILDERLIST-001' -Tag 'AC-BUILDERLIST-001' {
        $because = $Criteria['AC-BUILDERLIST-001'].Failure
        $list = [Builder.PowerShell.BuilderList[Item, ItemBuilder]]::new()
        $added = $list.New({ param($builder) $builder.WithName('first') }).New({ param($builder) $builder.WithName('second') })
        [object]::ReferenceEquals($added, $list) | Should -BeTrue -Because $because
        $list.Count | Should -Be 2 -Because $because
        $names = @(foreach ($builder in $list) { (Wait-Task $builder.BuildAsync()).ValueOrThrow().Resolved().Name })
        Test-SameSequence $names @('first', 'second') | Should -BeTrue -Because $because
    }
}
