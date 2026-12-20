using module Builder

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-DICT-001' -Tag 'AC-DICT-001' {
        $because = $Criteria['AC-DICT-001'].Failure
        [Builder.PowerShell.DictionaryBuilder[string, int]]::new().Build().Count | Should -Be 0 -Because $because
        $builder = [Builder.PowerShell.DictionaryBuilder[string, int]]::new()
        [object]::ReferenceEquals($builder.With('a', 1).With('b', 2).With('a', 3), $builder) | Should -BeTrue -Because $because
        $built = $builder.Build()
        ($built.Count -eq 2 -and $built['a'] -eq 3 -and $built['b'] -eq 2) | Should -BeTrue -Because $because
    }
}
