using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-STATE-003' -Tag 'AC-STATE-003' {
        $because = $Criteria['AC-STATE-003'].Failure
        foreach ($T in $Kinds) {
            $members = [System.Collections.Generic.List[string]]::new()
            $members.Add('Field')
            $failure = (Get-ValidatedType $T)::Failure($ValidationResult::new('err', $members))
            $members.Add('Other')
            ($failure.IsFailure -and $failure.ValidationResults.Count -eq 1) | Should -BeTrue -Because $because
            $failure.ValidationResult.ErrorMessage | Should -BeExactly 'err' -Because $because
            Test-SameSequence $failure.ValidationResult.MemberNames @('Field') | Should -BeTrue -Because $because
            # A validation error without members is kept too.
            $bare = (Get-ValidatedType $T)::Failure($ValidationResult::new('bare'))
            ($bare.IsFailure -and $bare.ValidationResult.ErrorMessage -ceq 'bare') | Should -BeTrue -Because $because
            @($bare.ValidationResult.MemberNames).Count | Should -Be 0 -Because $because
        }
    }
}
