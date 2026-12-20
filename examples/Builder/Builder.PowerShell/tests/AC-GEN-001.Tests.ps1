using module Builder
using module ./Targets/Targets.psd1
using module ./Targets/Targets.Builders.g.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GEN-001' -Tag 'AC-GEN-001' {
        $because = $Criteria['AC-GEN-001'].Failure
        $builder = [ProductBuilder]::new()
        [object]::ReferenceEquals($builder.WithName('Pen').WithPrice(3), $builder) | Should -BeTrue -Because $because
        $product = (Wait-Task $builder.BuildAsync()).ValueOrThrow().Resolved()
        ($product.Name -ceq 'Pen' -and $product.Price -eq 3) | Should -BeTrue -Because $because
        ($null -eq $product.Tags -and $null -eq $product.Scores) | Should -BeTrue -Because $because
        $empty = (Wait-Task ([ProductBuilder]::new().BuildAsync())).ValueOrThrow().Resolved()
        ($null -eq $empty.Name -and $null -eq $empty.Price) | Should -BeTrue -Because $because
    }
}
