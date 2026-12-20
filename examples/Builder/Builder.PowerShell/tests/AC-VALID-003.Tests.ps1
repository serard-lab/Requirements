using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-VALID-003' -Tag 'AC-VALID-003' {
        $because = $Criteria['AC-VALID-003'].Failure
        # The hook reads the switch when it runs: the test turns it on between the builds.
        $valid = [System.Collections.Generic.List[bool]]::new()
        $builder = [ProbeBuilder]::new()
        $builder.OnValidate = {
            if ($valid.Count) {
                [System.Threading.Tasks.Task]::FromResult([Result.PowerShell.Result[Builder.PowerShell.ValidationResult]]::Success([Builder.PowerShell.ValidationResult]::new()))
            } else {
                [ProbeBuilder]::Invalid(@('not yet'))
            }
        }
        (Wait-Task $builder.BuildAsync()).IsFailure | Should -BeTrue -Because $because
        $valid.Add($true)
        $built = Wait-Task $builder.BuildAsync()
        ($built.IsSuccess -and $built.ValueOrThrow().Resolved() -ceq 'made') | Should -BeTrue -Because $because
        ($builder.Validations() -eq 2 -and $builder.Instantiations() -eq 1) | Should -BeTrue -Because $because
    }
}
