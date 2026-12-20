using module Builder
using module ./Targets/Targets.psd1
using module ./Targets/Targets.Builders.g.psd1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GEN-009' -Tag 'AC-GEN-009' {
        $because = $Criteria['AC-GEN-009'].Failure
        $failed = Wait-Task ([StrictAccountBuilder]::new().BuildAsync([System.Threading.CancellationToken]::None))
        $failed.IsFailure | Should -BeTrue -Because $because
        $failed.Error | Should -BeOfType ([InvalidOperationException]) -Because $because
        $failed.Error.Message | Should -BeExactly 'Owner is required.' -Because $because
        $built = Wait-Task ([StrictAccountBuilder]::new().WithOwner('Ada').BuildAsync([System.Threading.CancellationToken]::None))
        ($built.IsSuccess -and $built.ValueOrThrow().Owner -ceq 'Ada') | Should -BeTrue -Because $because
    }
}
