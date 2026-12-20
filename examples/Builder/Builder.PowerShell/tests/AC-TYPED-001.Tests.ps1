using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-TYPED-001' -Tag 'AC-TYPED-001' {
        $because = $Criteria['AC-TYPED-001'].Failure
        $builder = [TypedProbeBuilder]::new([string[]] @('invalid', 'still invalid'))
        $built = Wait-Task $builder.BuildAsync([System.Threading.CancellationToken]::None)
        $built.IsFailure | Should -BeTrue -Because $because
        $built.Error | Should -BeOfType ([InvalidOperationException]) -Because $because
        $built.Error.Message | Should -BeExactly 'invalid; still invalid' -Because $because
        $builder.Instantiations | Should -Be 0 -Because $because
    }
}
