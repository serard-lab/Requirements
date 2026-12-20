using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-ENSURE-003' -Tag 'AC-ENSURE-003' {
        # The two Ensure differ only by their error factory, so the factory is typed.
        $because = $Criteria['AC-ENSURE-003'].Failure
        foreach ($T in $Kinds) {
            $calls = [ref] 0
            $failure = (Get-ValidatedType $T)::Failure((Get-ValidationError))
            $lazy = ConvertTo-Func $ValidationResult { Get-ValidationError 9 }
            $fromValue = ConvertTo-Func $T, $ValidationResult { Get-ValidationError 9 }
            Test-SameResult ($failure.Ensure({ $calls.Value++; $false }, $lazy)) $failure | Should -BeTrue -Because $because
            Test-SameResult ($failure.Ensure({ $calls.Value++; $false }, $fromValue)) $failure | Should -BeTrue -Because $because
            $calls.Value | Should -Be 0 -Because $because
        }
    }
}
