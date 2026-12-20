using module Builder
using module ./Targets/Targets.psd1
using module ./Targets/Targets.Builders.g.psd1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GEN-004' -Tag 'AC-GEN-004' {
        $because = $Criteria['AC-GEN-004'].Failure
        $built = Wait-Task ([StrictProductBuilder]::new().WithPrice(-1).BuildAsync())
        $built.IsFailure | Should -BeTrue -Because $because
        $messages = Split-ErrorMessage $built.ValidationResult
        Test-SameSet $messages @('Name is required.', 'Price is negative.', 'Prices start at 0.') | Should -BeTrue -Because $because
        # A member is named by the generated builder, whatever subclass validates it.
        $builderName = [ProductBuilder].FullName
        Test-SameSet @($built.ValidationResult.MemberNames) @("$builderName.Name", "$builderName.Price") | Should -BeTrue -Because $because
        (Wait-Task ([StrictProductBuilder]::new().WithName('Pen').WithPrice(0).BuildAsync())).IsSuccess | Should -BeTrue -Because $because
    }
}
