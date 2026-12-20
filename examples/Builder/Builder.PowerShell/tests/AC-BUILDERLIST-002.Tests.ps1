using module Builder
using module ./Probes/Objects.psm1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-BUILDERLIST-002' -Tag 'AC-BUILDERLIST-002' {
        $because = $Criteria['AC-BUILDERLIST-002'].Failure
        $list = [Builder.PowerShell.BuilderList[Item, ItemBuilder]]::new()
        $null = $list.New({ param($builder) $builder.WithName('a') }).New({ param($builder) $builder.WithName('b') })
        $references = $list.AsReferenceList()
        ($references.Count -eq 2 -and -not $references.Any()) | Should -BeTrue -Because $because
        @($list | Where-Object { -not $references.Contains($_.Reference()) }).Count | Should -Be 0 -Because $because
        foreach ($builder in $list) { $null = Wait-Task $builder.BuildAsync() }
        Test-SameSequence @($references.Select[string]({ param($item) $item.Name })) @('a', 'b') | Should -BeTrue -Because $because
    }
}
