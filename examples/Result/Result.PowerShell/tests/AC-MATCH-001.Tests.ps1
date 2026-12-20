using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MATCH-001' -Tag 'AC-MATCH-001' {
        # A script block writes the items of a list one by one, so the branch that returns the errors writes them as
        # one object, with the comma operator.
        $because = $Criteria['AC-MATCH-001'].Failure
        [Result.PowerShell.Result]::Success().Match[string]({ 'success' }, { 'failure' }) | Should -BeExactly 'success' -Because $because
        [Result.PowerShell.Result]::Failure().Match[string]({ 'success' }, { 'failure' }) | Should -BeExactly 'failure' -Because $because

        foreach ($T in $Kinds) {
            foreach ($E in $Kinds) {
                $value = Get-Sample $T
                $matched = (Get-ValidatedType $T)::Success($value).Match[object]({ param($v) $v }, { 'failure' })
                [object]::Equals($matched, $value) | Should -BeTrue -Because $because
                $validationError = Get-ValidationError
                $failure = (Get-ValidatedType $T)::Failure($validationError)
                [object]::Equals($failure.Match[object]({ 'success' }, { param($errors) , $errors }), 'success') | Should -BeFalse -Because $because
                $received = $failure.Match[object]({ , @() }, { param($errors) , $errors })
                ($received.Count -eq 1 -and (Test-SameErrorList $received @($validationError))) | Should -BeTrue -Because $because

                $matched = (Get-TypedType $T $E)::Success($value).Match[object]({ param($v) $v }, { 'failure' })
                [object]::Equals($matched, $value) | Should -BeTrue -Because $because
                $typedError = Get-Sample $E
                $matched = (Get-TypedType $T $E)::Failure($typedError).Match[object]({ 'success' }, { param($e) $e })
                [object]::Equals($matched, $typedError) | Should -BeTrue -Because $because
            }
        }
    }
}
