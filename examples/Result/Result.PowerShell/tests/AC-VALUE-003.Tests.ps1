using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-VALUE-003' -Tag 'AC-VALUE-003' {
        $because = $Criteria['AC-VALUE-003'].Failure
        foreach ($T in $Kinds) {
            $value = Get-Sample $T
            $seen = [System.Collections.Generic.List[object]]::new()
            $fallback = { param($errors) $seen.Add($errors.Count); Get-Sample $T ($errors.Count + 10) }
            $typedFallback = { param($e) $seen.Add($e); Get-Sample $T ($e.Length + 10) }
            $validated = Get-ValidatedType $T
            $typed = Get-TypedType $T ([string])
            [object]::Equals($validated::Success($value).ValueOrElse($fallback), $value) | Should -BeTrue -Because $because
            [object]::Equals($validated::Failure((Get-ValidationError)).ValueOrElse($fallback), (Get-Sample $T 11)) | Should -BeTrue -Because $because
            [object]::Equals($typed::Success($value).ValueOrElse($typedFallback), $value) | Should -BeTrue -Because $because
            [object]::Equals($typed::Failure('ee').ValueOrElse($typedFallback), (Get-Sample $T 12)) | Should -BeTrue -Because $because
            Test-SameSequence $seen @(1, 'ee') | Should -BeTrue -Because $because
        }
    }
}
