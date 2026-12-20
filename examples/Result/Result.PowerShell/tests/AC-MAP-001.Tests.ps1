using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MAP-001' -Tag 'AC-MAP-001' {
        $because = $Criteria['AC-MAP-001'].Failure
        foreach ($T in $Kinds) {
            foreach ($U in $Kinds) {
                $expected = Get-Sample $U 84
                $mapper = ConvertTo-Func $T, $U { $expected }
                $validated = (Get-ValidatedType $T)::Success((Get-Sample $T)).Map($mapper)
                ($validated.IsSuccess -and [object]::Equals($validated.Value, $expected)) | Should -BeTrue -Because $because
                $typed = (Get-TypedType $T ([string]))::Success((Get-Sample $T)).Map($mapper)
                $typed | Should -Be ((Get-TypedType $U ([string]))::Success($expected)) -Because $because
            }
        }
    }
}
