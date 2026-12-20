using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MAP-003' -Tag 'AC-MAP-003' {
        throw $Criteria['AC-MAP-003'].Failure
    }
}
