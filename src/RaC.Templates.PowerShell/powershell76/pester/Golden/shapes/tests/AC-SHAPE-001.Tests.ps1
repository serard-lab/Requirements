using module Shapes

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Shapes.Requirements.g.psd1')
}

Describe 'SHAPES' {
    It 'SHAPES:AC-SHAPE-001' -Tag 'AC-SHAPE-001' {
        throw $Criteria['AC-SHAPE-001'].Failure
    }
}
