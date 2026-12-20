using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-STATE-004' -Tag 'AC-STATE-004' {
        $because = $Criteria['AC-STATE-004'].Failure
        foreach ($T in $Kinds) {
            foreach ($E in $Kinds) {
                $expected = Get-Sample $E
                $failure = (Get-TypedType $T $E)::Failure($expected)
                ($failure.IsFailure -and [object]::Equals($failure.Error, $expected)) | Should -BeTrue -Because $because
            }
        }
    }
}
