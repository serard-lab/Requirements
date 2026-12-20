using module Builder
using module ./Targets/Targets.psd1
using module ./Targets/Targets.Builders.g.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GEN-003' -Tag 'AC-GEN-003' {
        $because = $Criteria['AC-GEN-003'].Failure
        $given = [OrderLine]@{ Sku = 'GIVEN'; Quantity = 5 }
        $builder = [OrderBuilder]::new()
        $null = $builder.WithLine({ param($line) $line.WithSku('A').WithQuantity(1) }).WithLine($given)
        $null = $builder.WithExtra('gift', { param($line) $line.WithSku('G') })
        $order = (Wait-Task $builder.BuildAsync()).ValueOrThrow().Resolved()
        # The given lines come before the built ones.
        Test-SameSequence @($order.Lines | ForEach-Object Sku) @('GIVEN', 'A') | Should -BeTrue -Because $because
        [object]::ReferenceEquals($order.Lines[0], $given) | Should -BeTrue -Because $because
        ($order.Extras.Count -eq 1 -and $order.Extras['gift'].Sku -ceq 'G') | Should -BeTrue -Because $because

        # A bulk configuration replaces the lines added before it.
        $replacing = [OrderBuilder]::new()
        $null = $replacing.WithLine({ param($line) $line.WithSku('dropped') })
        $null = $replacing.WithLines({ param($lines) $null = $lines.Add({ param($line) $line.WithSku('X') }).Add([OrderLine]@{ Sku = 'Y' }) })
        $null = $replacing.WithExtras({ param($extras) $null = $extras.With('k', [OrderLine]@{ Sku = 'K' }) })
        $replaced = (Wait-Task $replacing.BuildAsync()).ValueOrThrow().Resolved()
        Test-SameSequence @($replaced.Lines | ForEach-Object Sku) @('Y', 'X') | Should -BeTrue -Because $because
        $replaced.Extras['k'].Sku | Should -BeExactly 'K' -Because $because

        $givenLines = [System.Collections.Generic.List[OrderLine]]::new()
        $givenLines.Add($given)
        $kept = (Wait-Task ([OrderBuilder]::new().WithLines($givenLines).BuildAsync())).ValueOrThrow().Resolved()
        [object]::ReferenceEquals($kept.Lines, $givenLines) | Should -BeTrue -Because $because
    }
}
