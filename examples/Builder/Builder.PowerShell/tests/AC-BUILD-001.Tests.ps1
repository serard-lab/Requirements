using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-BUILD-001' -Tag 'AC-BUILD-001' {
        $because = $Criteria['AC-BUILD-001'].Failure
        $builder = [ProbeBuilder]::new()
        $built = Wait-Task $builder.BuildAsync()
        ($built.IsSuccess -and $built.ValueOrThrow().IsResolved -and $built.ValueOrThrow().Resolved() -ceq 'made') | Should -BeTrue -Because $because
        Test-SameSequence $builder.Calls() @('validate', 'instantiate') | Should -BeTrue -Because $because
    }
}
