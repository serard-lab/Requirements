using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-BUILD-006' -Tag 'AC-BUILD-006' {
        $because = $Criteria['AC-BUILD-006'].Failure
        $builder = [ProbeBuilder]::new()
        $builder.OnInstantiate = {
            $failure = [System.ComponentModel.DataAnnotations.ValidationResult]::new('instantiate failed', [string[]] @('Name'))
            [System.Threading.Tasks.Task]::FromResult([Result.PowerShell.Result[Builder.PowerShell.Reference[string]]]::Failure($failure))
        }
        $built = Wait-Task $builder.BuildAsync()
        ($built.IsFailure -and $built.ValidationResult.ErrorMessage -ceq 'instantiate failed') | Should -BeTrue -Because $because
        Test-SameSequence @($built.ValidationResult.MemberNames) @('Name') | Should -BeTrue -Because $because
        $builder.Reference().IsResolved | Should -BeFalse -Because $because
    }
}
