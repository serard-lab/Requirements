using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-RECOVER-001' -Tag 'AC-RECOVER-001' {
        $because = $Criteria['AC-RECOVER-001'].Failure
        foreach ($T in $Kinds) {
            foreach ($E in $Kinds) {
                $validated = Get-ValidatedType $T
                $fallback = Get-Sample $T 7
                $validationError = Get-ValidationError
                $seen = [System.Collections.Generic.List[object]]::new()
                $recovered = $validated::Failure($validationError).Recover({ param($errors) $seen.Add($errors); $fallback })
                Test-SameResult $recovered ($validated::Success($fallback)) | Should -BeTrue -Because $because
                ($seen.Count -eq 1 -and (Test-SameErrorList $seen[0] @($validationError))) | Should -BeTrue -Because $because
                $success = $validated::Success((Get-Sample $T))
                Test-SameResult ($success.Recover({ $seen.Add(@()); $fallback })) $success | Should -BeTrue -Because $because
                $seen.Count | Should -Be 1 -Because $because

                $typed = Get-TypedType $T $E
                $typedError = Get-Sample $E
                $typedSeen = [System.Collections.Generic.List[object]]::new()
                $typed::Failure($typedError).Recover({ param($e) $typedSeen.Add($e); $fallback }) | Should -Be ($typed::Success($fallback)) -Because $because
                $typedSuccess = $typed::Success((Get-Sample $T))
                $typedSuccess.Recover({ param($e) $typedSeen.Add($e); $fallback }) | Should -Be $typedSuccess -Because $because
                Test-SameSequence $typedSeen @($typedError) | Should -BeTrue -Because $because
            }
        }
    }
}
