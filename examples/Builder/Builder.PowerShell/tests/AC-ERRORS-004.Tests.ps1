using module Builder
using module ./Probes/Objects.psm1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-ERRORS-004' -Tag 'AC-ERRORS-004' {
        $because = $Criteria['AC-ERRORS-004'].Failure
        $validation = [Builder.PowerShell.ValidationResult]::new()
        $validation.AddErrors([Builder.PowerShell.MemberName]::new('Name', [Item]), [Exception[]] @())
        $validation.IsSuccess | Should -BeFalse -Because $because
        $failure = $validation.ToDataAnnotationsValidationResult()
        $failure.ErrorMessage | Should -BeExactly 'Validation failed.' -Because $because
        Test-SameSequence @($failure.MemberNames) @("$([Item].FullName).Name") | Should -BeTrue -Because $because
    }
}
