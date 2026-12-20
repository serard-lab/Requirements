using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-BUILD-003' -Tag 'AC-BUILD-003' {
        $because = $Criteria['AC-BUILD-003'].Failure
        $builder = [ProbeBuilder]::new()
        $reference = $builder.Reference()
        $reference.IsResolved | Should -BeFalse -Because $because
        $first = Wait-Task $builder.BuildAsync()
        $second = Wait-Task $builder.BuildAsync([Builder.PowerShell.VisitedObjects]::new())
        [object]::ReferenceEquals($first.ValueOrThrow(), $reference) | Should -BeTrue -Because $because
        [object]::ReferenceEquals($second.ValueOrThrow(), $reference) | Should -BeTrue -Because $because
        ($builder.Validations() -eq 1 -and $builder.Instantiations() -eq 1) | Should -BeTrue -Because $because
    }
}
