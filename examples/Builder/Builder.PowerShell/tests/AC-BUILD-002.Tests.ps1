using module Builder
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-BUILD-002' -Tag 'AC-BUILD-002' {
        $because = $Criteria['AC-BUILD-002'].Failure
        $builder = [ProbeBuilder]::new()
        # Twenty threads build at once. The hooks of the builder are methods of its class, which run on any thread.
        $builds = @(0..19 | ForEach-Object -ThrottleLimit 20 -Parallel {
                ($using:builder).BuildAsync($null, [System.Threading.CancellationToken]::None).GetAwaiter().GetResult()
            })
        $builds.Count | Should -Be 20 -Because $because
        @($builds | Where-Object { -not $_.IsSuccess }).Count | Should -Be 0 -Because $because
        $first = $builds[0].ValueOrThrow()
        @($builds | Where-Object { -not [object]::ReferenceEquals($_.ValueOrThrow(), $first) }).Count | Should -Be 0 -Because $because
        ($builder.Instantiations() -eq 1 -and $first.Resolved() -ceq 'made') | Should -BeTrue -Because $because
    }
}
