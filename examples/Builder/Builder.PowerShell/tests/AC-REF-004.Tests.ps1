using module Builder

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-REF-004' -Tag 'AC-REF-004' {
        $because = $Criteria['AC-REF-004'].Failure
        # Twenty rounds of 32 threads, in one parallel run: the threads of a round resolve its reference at once, and a
        # thread whose resolution wins writes the value.
        $references = @(foreach ($round in 0..19) { [Builder.PowerShell.Reference[string]]::new() })
        $winners = @(0..639 | ForEach-Object -ThrottleLimit 32 -Parallel {
                $index = $_
                $round = [int][Math]::Floor($index / 32)
                try {
                    $null = ($using:references)[$round].Resolve("value-$index")
                    [pscustomobject]@{ Round = $round; Value = "value-$index" }
                } catch {
                    Write-Verbose "Round $round has another value: $($_.Exception.Message)"
                }
            })
        foreach ($round in 0..19) {
            $won = @($winners | Where-Object Round -EQ $round)
            ($won.Count -eq 1 -and $references[$round].Resolved() -ceq $won[0].Value) | Should -BeTrue -Because $because
        }
    }
}
