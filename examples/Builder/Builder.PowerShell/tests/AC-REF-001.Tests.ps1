using module Builder

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-REF-001' -Tag 'AC-REF-001' {
        $because = $Criteria['AC-REF-001'].Failure
        foreach ($kind in $Kinds) {
            $referenceType = Get-ReferenceType $kind
            foreach ($reference in @($referenceType::new(), $referenceType::Unresolved())) {
                $reference.IsResolved | Should -BeFalse -Because $because
                $read = $null
                $reference.TryResolved([ref] $read) | Should -BeFalse -Because $because
                [object]::Equals($read, (Get-DefaultValue $kind)) | Should -BeTrue -Because $because
                $thrown = Get-Thrown ([Builder.PowerShell.ReferenceNotResolvedException]) { $reference.Resolved() }
                $thrown.Message | Should -BeExactly 'Reference not resolved.' -Because $because
            }
            [object]::ReferenceEquals($referenceType::Unresolved(), $referenceType::Unresolved()) | Should -BeFalse -Because $because
        }
    }
}
