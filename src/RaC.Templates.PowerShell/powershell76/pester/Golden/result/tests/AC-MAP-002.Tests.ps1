using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MAP-002' -Tag 'AC-MAP-002' {
        throw $Criteria['AC-MAP-002'].Failure
    }
}
