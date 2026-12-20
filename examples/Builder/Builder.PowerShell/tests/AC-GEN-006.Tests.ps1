using module Builder
using module ./Targets/Targets.psd1
using module ./Targets/Targets.Builders.g.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GEN-006' -Tag 'AC-GEN-006' {
        $because = $Criteria['AC-GEN-006'].Failure
        $point = (Wait-Task ([PointBuilder]::new().WithX(1).WithY(2).BuildAsync())).ValueOrThrow().Resolved()
        ($point.X -eq 1 -and $point.Y -eq 2 -and $point.MadeByConstructor) | Should -BeTrue -Because $because
    }
}
