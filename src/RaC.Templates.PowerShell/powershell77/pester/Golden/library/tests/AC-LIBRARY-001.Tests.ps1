using module Library

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Library.Requirements.g.psd1')
}

Describe 'LIBRARY' {
    It 'LIBRARY:AC-LIBRARY-001' -Tag 'AC-LIBRARY-001' {
        throw $Criteria['AC-LIBRARY-001'].Failure
    }
}
