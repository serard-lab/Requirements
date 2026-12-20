using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-TYPED-002' -Tag 'AC-TYPED-002' {
        $because = $Criteria['AC-TYPED-002'].Failure
        $builder = [TypedProbeBuilder]::new()
        $built = Wait-Task $builder.BuildAsync([System.Threading.CancellationToken]::None)
        $built | Should -Be ([Result.PowerShell.Result[string, InvalidOperationException]]::Success('typed')) -Because $because
        $builder.Instantiations | Should -Be 1 -Because $because
    }
}
