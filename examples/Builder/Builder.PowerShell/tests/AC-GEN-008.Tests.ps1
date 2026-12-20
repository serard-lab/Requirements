using module Builder
using module ./Targets/Targets.psd1
using module ./Targets/Targets.Builders.g.psd1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GEN-008' -Tag 'AC-GEN-008' {
        $because = $Criteria['AC-GEN-008'].Failure
        # PowerShell has no abstract class: the generated builder refuses to be made, except as a subclass.
        Get-Thrown ([InvalidOperationException]) { [LabelBuilder]::new() } | Should -BeOfType ([InvalidOperationException]) -Because $because
        $label = (Wait-Task ([UpperLabelBuilder]::new().WithText('hello').BuildAsync())).ValueOrThrow().Resolved()
        $label.Text | Should -BeExactly 'HELLO' -Because $because
    }
}
