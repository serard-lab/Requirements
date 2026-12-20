using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-TAP-001' -Tag 'AC-TAP-001' {
        $because = $Criteria['AC-TAP-001'].Failure
        foreach ($T in $Kinds) {
            $value = Get-Sample $T
            $seen = [System.Collections.Generic.List[object]]::new()
            $add = { param($v) $seen.Add($v) }
            $validated = Get-ValidatedType $T
            $success = $validated::Success($value)
            ([object]::ReferenceEquals($success.Tap($add), $success) -or (Test-SameResult ($success.Tap({})) $success)) | Should -BeTrue -Because $because
            $failure = $validated::Failure((Get-ValidationError))
            Test-SameResult ($failure.Tap($add)) $failure | Should -BeTrue -Because $because
            $typed = Get-TypedType $T ([string])
            $typedSuccess = $typed::Success($value)
            $typedSuccess.Tap($add) | Should -Be $typedSuccess -Because $because
            $typedFailure = $typed::Failure('e')
            $typedFailure.Tap($add) | Should -Be $typedFailure -Because $because
            Test-SameSequence $seen @($value, $value) | Should -BeTrue -Because $because
        }
    }
}
