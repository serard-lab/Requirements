using module Builder

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-REF-002' -Tag 'AC-REF-002' {
        $because = $Criteria['AC-REF-002'].Failure
        foreach ($kind in $Kinds) {
            $referenceType = Get-ReferenceType $kind
            $reference = $referenceType::new()
            $value = Get-Sample $kind 1
            [object]::ReferenceEquals($reference.Resolve($value), $reference) | Should -BeTrue -Because $because
            $read = $null
            ($reference.IsResolved -and $reference.TryResolved([ref] $read) -and [object]::Equals($read, $value)) | Should -BeTrue -Because $because
            [object]::Equals($reference.Resolved(), $value) | Should -BeTrue -Because $because
            $thrown = Get-Thrown ([InvalidOperationException]) { $reference.Resolve((Get-Sample $kind 2)) }
            $thrown.Message | Should -BeExactly 'Reference already resolved.' -Because $because
            [object]::Equals($reference.Resolved(), $value) | Should -BeTrue -Because $because
            if (-not $kind.IsValueType) {
                # PowerShell gives a string parameter an empty string for $null: NullString is the null string.
                Get-Thrown ([ArgumentNullException]) { $referenceType::new().Resolve([NullString]::Value) } |
                    Should -BeOfType ([ArgumentNullException]) -Because $because
            }
        }
    }
}
