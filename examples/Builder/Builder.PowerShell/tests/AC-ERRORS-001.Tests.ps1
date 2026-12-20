using module Builder

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-ERRORS-001' -Tag 'AC-ERRORS-001' {
        $because = $Criteria['AC-ERRORS-001'].Failure
        $validation = [Builder.PowerShell.ValidationResult]::new()
        $validation.IsSuccess | Should -BeTrue -Because $because
        $failure = $validation.ToDataAnnotationsValidationResult()
        ($failure.ErrorMessage -ceq 'Validation failed.' -and @($failure.MemberNames).Count -eq 0) | Should -BeTrue -Because $because
    }
}
