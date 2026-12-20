using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-BUILD-007' -Tag 'AC-BUILD-007' {
        $because = $Criteria['AC-BUILD-007'].Failure
        $cancelled = [System.Threading.CancellationToken]::new($true)
        $builder = [ProbeBuilder]::new()
        Get-Thrown ([OperationCanceledException]) { Wait-Task $builder.BuildAsync($null, $cancelled) } |
            Should -BeOfType ([OperationCanceledException]) -Because $because
        $builder.Calls().Count | Should -Be 0 -Because $because
        # A built builder has nothing left to do: it returns its reference.
        $null = Wait-Task $builder.BuildAsync()
        $again = Wait-Task $builder.BuildAsync($null, $cancelled)
        ($again.IsSuccess -and [object]::ReferenceEquals($again.ValueOrThrow(), $builder.Reference())) | Should -BeTrue -Because $because
    }
}
