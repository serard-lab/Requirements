using module Builder
using module ./Targets/Targets.psd1
using module ./Targets/Targets.Builders.g.psd1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GEN-005' -Tag 'AC-GEN-005' {
        $because = $Criteria['AC-GEN-005'].Failure
        $builder = [StrictProductBuilder]::new().WithName('Pen').WithTag('a').WithTag('').WithTag('b').WithTag('')
        $built = Wait-Task $builder.BuildAsync()
        $builderName = [ProductBuilder].FullName
        $built.IsFailure | Should -BeTrue -Because $because
        Test-SameSet @($built.ValidationResult.MemberNames) @("$builderName.Tags[1]", "$builderName.Tags[3]") | Should -BeTrue -Because $because
        Test-SameSet (Split-ErrorMessage $built.ValidationResult) @('Tag 1 is empty.', 'Tag 3 is empty.') | Should -BeTrue -Because $because
    }
}
