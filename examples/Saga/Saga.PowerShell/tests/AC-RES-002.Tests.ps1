using module Saga

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Saga.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'SAGA' {
    It 'SAGA:AC-RES-002' -Tag 'AC-RES-002' {
        $because = $Criteria['AC-RES-002'].Failure
        foreach ($retry in $Scopes) {
            $saga = New-OrderSaga -Retry $retry
            $null = $saga.Handle([Saga.PowerShell.OrderPlaced]::new($Order, 'E1'))
            $reserved = [Saga.PowerShell.StockReserved]::new($Order, 'E2')
            $saga.Handle($reserved) | Should -Be ([Saga.PowerShell.RequestPayment]::new($Order, 1)) -Because $because
            $saga.Handle($reserved) | Should -BeNullOrEmpty -Because $because
        }
    }
}
