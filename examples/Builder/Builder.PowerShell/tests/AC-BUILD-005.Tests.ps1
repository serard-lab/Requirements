using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-BUILD-005' -Tag 'AC-BUILD-005' {
        $because = $Criteria['AC-BUILD-005'].Failure
        $builder = [ProbeBuilder]::new()
        $builder.OnInstantiate = {
            $other = [Builder.PowerShell.Reference[string]]::Unresolved()
            [System.Threading.Tasks.Task]::FromResult([Result.PowerShell.Result[Builder.PowerShell.Reference[string]]]::Success($other))
        }
        $built = Wait-Task $builder.BuildAsync()
        $built.IsFailure | Should -BeTrue -Because $because
        $built.ValidationResult.ErrorMessage | Should -BeExactly 'Instantiate must return the provided reference or a resolved reference.' -Because $because
        $builder.Reference().IsResolved | Should -BeFalse -Because $because
    }
}
