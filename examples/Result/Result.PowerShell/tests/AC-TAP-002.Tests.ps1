using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-TAP-002' -Tag 'AC-TAP-002' {
        $because = $Criteria['AC-TAP-002'].Failure
        foreach ($T in $Kinds) {
            $validationError = Get-ValidationError
            $seen = [System.Collections.Generic.List[object]]::new()
            $add = { param($errors) $seen.Add($errors) }
            $validated = Get-ValidatedType $T
            $failure = $validated::Failure($validationError)
            Test-SameResult ($failure.TapError($add)) $failure | Should -BeTrue -Because $because
            $success = $validated::Success((Get-Sample $T))
            Test-SameResult ($success.TapError($add)) $success | Should -BeTrue -Because $because
            ($seen.Count -eq 1 -and (Test-SameErrorList $seen[0] @($validationError))) | Should -BeTrue -Because $because

            $typedSeen = [System.Collections.Generic.List[object]]::new()
            $typedAdd = { param($e) $typedSeen.Add($e) }
            $typed = Get-TypedType $T ([string])
            $typedFailure = $typed::Failure('e')
            $typedFailure.TapError($typedAdd) | Should -Be $typedFailure -Because $because
            $typedSuccess = $typed::Success((Get-Sample $T))
            $typedSuccess.TapError($typedAdd) | Should -Be $typedSuccess -Because $because
            Test-SameSequence $typedSeen @('e') | Should -BeTrue -Because $because
        }
    }
}
