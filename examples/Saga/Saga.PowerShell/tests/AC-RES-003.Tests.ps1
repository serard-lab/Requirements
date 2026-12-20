using module Saga

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Saga.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'SAGA' {
    It 'SAGA:AC-RES-003' -Tag 'AC-RES-003' {
        $because = $Criteria['AC-RES-003'].Failure
        foreach ($retry in $Scopes) {
            $saga = New-OrderSaga -Retry $retry
            $saga.Handle([Saga.PowerShell.OrderPlaced]::new($Order, 'E1')) |
                Should -Be ([Saga.PowerShell.ReserveStock]::new($Order)) -Because $because
            $saga.Handle([Saga.PowerShell.StockReserved]::new('O99', 'E2')) | Should -BeNullOrEmpty -Because $because
            $saga.Handle([Saga.PowerShell.StockReserved]::new($Order, 'E3')) |
                Should -Be ([Saga.PowerShell.RequestPayment]::new($Order, 1)) -Because $because
            $saga.Handle([Saga.PowerShell.StockReserved]::new($Order, 'E4')) | Should -BeNullOrEmpty -Because $because
        }
    }
}
