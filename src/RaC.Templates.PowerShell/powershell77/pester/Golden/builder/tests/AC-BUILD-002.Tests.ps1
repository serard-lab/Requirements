using module Builder

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-BUILD-002' -Tag 'AC-BUILD-002' {
        throw $Criteria['AC-BUILD-002'].Failure
    }
}
