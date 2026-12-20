using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GRAPH-001' -Tag 'AC-GRAPH-001' {
        $because = $Criteria['AC-GRAPH-001'].Failure
        # The hook keeps the nested build in a list of the test: a variable that it set would be its own.
        $nested = [System.Collections.Generic.List[object]]::new()
        $builder = [ProbeBuilder]::new()
        $builder.OnInstantiate = {
            param($reference, $visitedObjects, $cancellationToken)
            $nested.Add((Wait-Task $builder.BuildAsync($visitedObjects, $cancellationToken)))
            [System.Threading.Tasks.Task]::FromResult([Result.PowerShell.Result[Builder.PowerShell.Reference[string]]]::Success($reference.Resolve('recursive')))
        }
        $built = Wait-Task $builder.BuildAsync()
        # The nested build met the builder in the visited objects: it returned the reference before its resolution.
        ($nested.Count -eq 1 -and $nested[0].IsSuccess) | Should -BeTrue -Because $because
        [object]::ReferenceEquals($nested[0].ValueOrThrow(), $builder.Reference()) | Should -BeTrue -Because $because
        ($built.ValueOrThrow().Resolved() -ceq 'recursive' -and $builder.Instantiations() -eq 1) | Should -BeTrue -Because $because
    }
}
