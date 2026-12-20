using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-TRY-001' -Tag 'AC-TRY-001' {
        $because = $Criteria['AC-TRY-001'].Failure
        foreach ($T in $Kinds) {
            $value = Get-Sample $T
            Invoke-FromTry $T { $value } | Should -Be ((Get-TypedType $T ([InvalidOperationException]))::Success($value)) -Because $because
        }
    }
}
