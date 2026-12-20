using module Builder
using module ./Targets/Targets.psd1
using module ./Targets/Targets.Builders.g.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GEN-002' -Tag 'AC-GEN-002' {
        $because = $Criteria['AC-GEN-002'].Failure
        $builder = [ProductBuilder]::new().WithTag('new').WithTag('sale').WithScore('math', 1).WithScore('art', 2).WithScore('math', 3)
        $product = (Wait-Task $builder.BuildAsync()).ValueOrThrow().Resolved()
        Test-SameSequence @($product.Tags) @('new', 'sale') | Should -BeTrue -Because $because
        ($product.Scores.Count -eq 2 -and $product.Scores['math'] -eq 3 -and $product.Scores['art'] -eq 2) | Should -BeTrue -Because $because

        $tags = [System.Collections.Generic.List[string]]::new()
        $tags.Add('kept')
        $scores = [System.Collections.Generic.Dictionary[string, int]]::new()
        $scores['kept'] = 1
        $given = (Wait-Task ([ProductBuilder]::new().WithTags($tags).WithScores($scores).BuildAsync())).ValueOrThrow().Resolved()
        ([object]::ReferenceEquals($given.Tags, $tags) -and [object]::ReferenceEquals($given.Scores, $scores)) | Should -BeTrue -Because $because
        $configuring = [ProductBuilder]::new().WithScores({ param($entries) $null = $entries.With('x', 9) })
        $configured = (Wait-Task $configuring.BuildAsync()).ValueOrThrow().Resolved()
        ($configured.Scores.Count -eq 1 -and $configured.Scores['x'] -eq 9) | Should -BeTrue -Because $because
    }
}
