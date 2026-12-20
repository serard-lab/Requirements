using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MAP-004' -Tag 'AC-MAP-004' {
        throw $Criteria['AC-MAP-004'].Failure
    }
}
