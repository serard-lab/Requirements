using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-VALID-001' -Tag 'AC-VALID-001' {
        $because = $Criteria['AC-VALID-001'].Failure
        $builder = [ProbeBuilder]::new()
        $builder.OnValidate = { [ProbeBuilder]::Invalid(@('too short', 'not a word')) }
        $built = Wait-Task $builder.BuildAsync()
        ($built.IsFailure -and $builder.Instantiations() -eq 0 -and -not $builder.Reference().IsResolved) | Should -BeTrue -Because $because
        # The messages of one member keep their order. A member is named by the full name of its type.
        $built.ValidationResult.ErrorMessage | Should -BeExactly 'too short; not a word' -Because $because
        Test-SameSequence @($built.ValidationResult.MemberNames) @("$([ProbeBuilder].FullName).Name") | Should -BeTrue -Because $because
    }
}
