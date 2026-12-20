using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-ENSURE-001' -Tag 'AC-ENSURE-001' {
        # The two Ensure differ only by their error factory, so the factory is typed: with a script block, PowerShell
        # could take either.
        $because = $Criteria['AC-ENSURE-001'].Failure
        foreach ($T in $Kinds) {
            $success = (Get-ValidatedType $T)::Success((Get-Sample $T))
            $lazy = ConvertTo-Func $ValidationResult { Get-ValidationError 9 }
            $fromValue = ConvertTo-Func $T, $ValidationResult { Get-ValidationError 9 }
            Test-SameResult ($success.Ensure({ $true }, $lazy)) $success | Should -BeTrue -Because $because
            Test-SameResult ($success.Ensure({ $true }, $fromValue)) $success | Should -BeTrue -Because $because
        }
    }
}
