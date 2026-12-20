using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GRAPH-002' -Tag 'AC-GRAPH-002' {
        $because = $Criteria['AC-GRAPH-002'].Failure
        $built = Wait-Task ([TeamBuilder]::new('Core', [string[]] @('Ada', 'Grace')).BuildAsync())
        $team = $built.ValueOrThrow().Resolved()
        $team.Name | Should -BeExactly 'Core' -Because $because
        Test-SameSequence @($team.Members | ForEach-Object Name) @('Ada', 'Grace') | Should -BeTrue -Because $because
        @($team.Members | Where-Object { -not [object]::ReferenceEquals($_.Team, $team) }).Count | Should -Be 0 -Because $because
    }
}
