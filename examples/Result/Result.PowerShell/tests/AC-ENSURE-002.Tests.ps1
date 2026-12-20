using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-ENSURE-002' -Tag 'AC-ENSURE-002' {
        # The two Ensure differ only by their error factory, so the factory is typed.
        $because = $Criteria['AC-ENSURE-002'].Failure
        foreach ($T in $Kinds) {
            $value = Get-Sample $T
            $success = (Get-ValidatedType $T)::Success($value)
            $rejected = $success.Ensure({ $false }, (ConvertTo-Func $ValidationResult { Get-ValidationError 9 }))
            ($rejected.IsFailure -and (Test-SameErrorList $rejected.ValidationResults @(Get-ValidationError 9))) | Should -BeTrue -Because $because
            $computed = $success.Ensure({ $false }, (ConvertTo-Func $T, $ValidationResult { param($v) $ValidationResult::new("rejected $v", [string[]] @('Value')) }))
            $expected = $ValidationResult::new("rejected $value", [string[]] @('Value'))
            ($computed.IsFailure -and (Test-SameErrorList $computed.ValidationResults @($expected))) | Should -BeTrue -Because $because
        }
    }
}
