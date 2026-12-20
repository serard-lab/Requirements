using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MAP-001' -Tag 'AC-MAP-001' {
        throw $Criteria['AC-MAP-001'].Failure
    }
}
