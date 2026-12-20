using module Builder

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-REF-003' -Tag 'AC-REF-003' {
        $because = $Criteria['AC-REF-003'].Failure
        foreach ($kind in $Kinds) {
            $referenceType = Get-ReferenceType $kind
            $value = Get-Sample $kind
            foreach ($reference in @($referenceType::new($value), $referenceType::Resolved($value))) {
                ($reference.IsResolved -and [object]::Equals($reference.Resolved(), $value)) | Should -BeTrue -Because $because
                Get-Thrown ([InvalidOperationException]) { $reference.Resolve($value) } |
                    Should -BeOfType ([InvalidOperationException]) -Because $because
            }
        }
    }
}
