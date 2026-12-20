using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-VALUE-002' -Tag 'AC-VALUE-002' {
        $because = $Criteria['AC-VALUE-002'].Failure
        foreach ($T in $Kinds) {
            $value = Get-Sample $T
            $fallback = Get-Sample $T 7
            $validated = Get-ValidatedType $T
            $typed = Get-TypedType $T ([string])
            [object]::Equals($validated::Success($value).ValueOrDefault($fallback), $value) | Should -BeTrue -Because $because
            [object]::Equals($validated::Failure((Get-ValidationError)).ValueOrDefault($fallback), $fallback) | Should -BeTrue -Because $because
            [object]::Equals($typed::Success($value).ValueOrDefault($fallback), $value) | Should -BeTrue -Because $because
            [object]::Equals($typed::Failure('e').ValueOrDefault($fallback), $fallback) | Should -BeTrue -Because $because
        }
    }
}
