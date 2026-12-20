using module Builder
using module ./Probes/Objects.psm1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-ERRORS-003' -Tag 'AC-ERRORS-003' {
        $because = $Criteria['AC-ERRORS-003'].Failure
        $validation = [Builder.PowerShell.ValidationResult]::new()
        $name = [Builder.PowerShell.MemberName]::new('Name', [Item])
        Get-Thrown ([ArgumentNullException]) { $validation.AddError($name, $null) } |
            Should -BeOfType ([ArgumentNullException]) -Because $because
        Get-Thrown ([ArgumentNullException]) { $validation.AddErrors($name, $null) } |
            Should -BeOfType ([ArgumentNullException]) -Because $because
        Get-Thrown ([ArgumentNullException]) { $validation.AddErrors($null) } |
            Should -BeOfType ([ArgumentNullException]) -Because $because
        $validation.IsSuccess | Should -BeTrue -Because $because
    }
}
