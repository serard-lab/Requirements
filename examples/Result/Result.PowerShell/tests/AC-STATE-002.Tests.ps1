using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-STATE-002' -Tag 'AC-STATE-002' {
        $because = $Criteria['AC-STATE-002'].Failure
        foreach ($T in $Kinds) {
            foreach ($E in $Kinds) {
                $value = Get-Sample $T
                $validated = (Get-ValidatedType $T)::Success($value)
                ($validated.IsSuccess -and [object]::Equals($validated.Value, $value)) | Should -BeTrue -Because $because
                ($validated.ValidationResults.Count -eq 0 -and $null -eq $validated.ValidationResult) | Should -BeTrue -Because $because
                $typed = (Get-TypedType $T $E)::Success($value)
                ($typed.IsSuccess -and [object]::Equals($typed.Value, $value)) | Should -BeTrue -Because $because
            }
        }
    }
}
