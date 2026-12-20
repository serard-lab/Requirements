using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-BUILD-004' -Tag 'AC-BUILD-004' {
        $because = $Criteria['AC-BUILD-004'].Failure
        $builder = [ProbeBuilder]::new()
        $builder.OnInstantiate = {
            $other = [Builder.PowerShell.Reference[string]]::Resolved('from another reference')
            [System.Threading.Tasks.Task]::FromResult([Result.PowerShell.Result[Builder.PowerShell.Reference[string]]]::Success($other))
        }
        $built = Wait-Task $builder.BuildAsync()
        ($built.IsSuccess -and [object]::ReferenceEquals($built.ValueOrThrow(), $builder.Reference())) | Should -BeTrue -Because $because
        $builder.Reference().Resolved() | Should -BeExactly 'from another reference' -Because $because
    }
}
