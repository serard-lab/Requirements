using module Builder
using module ./Targets/Targets.psd1
using module ./Targets/Targets.Builders.g.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-GEN-007' -Tag 'AC-GEN-007' {
        $because = $Criteria['AC-GEN-007'].Failure
        $money = (Wait-Task ([MoneyBuilder]::new().WithAmount(9.5d).WithCurrency('EUR').BuildAsync())).ValueOrThrow().Resolved()
        ($money.Amount -eq 9.5d -and $money.Currency -ceq 'EUR' -and $money.MadeByFactory) | Should -BeTrue -Because $because
    }
}
