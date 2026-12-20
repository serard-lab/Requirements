using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-VALID-002' -Tag 'AC-VALID-002' {
        $because = $Criteria['AC-VALID-002'].Failure
        $builder = [ProbeBuilder]::new()
        $builder.OnValidate = {
            $failure = [System.ComponentModel.DataAnnotations.ValidationResult]::new('validate step failed', [string[]] @('Source'))
            [System.Threading.Tasks.Task]::FromResult([Result.PowerShell.Result[Builder.PowerShell.ValidationResult]]::Failure($failure))
        }
        $built = Wait-Task $builder.BuildAsync()
        ($built.IsFailure -and $built.ValidationResult.ErrorMessage -ceq 'validate step failed') | Should -BeTrue -Because $because
        Test-SameSequence @($built.ValidationResult.MemberNames) @('Source') | Should -BeTrue -Because $because
        $builder.Instantiations() | Should -Be 0 -Because $because
    }
}
