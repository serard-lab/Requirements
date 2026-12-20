using module Builder

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-BUILD-001' -Tag 'AC-BUILD-001' {
        throw $Criteria['AC-BUILD-001'].Failure
    }
}
