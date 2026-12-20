using module Saga

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Saga.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'SAGA' {
    It 'SAGA:AC-COMP-002' -Tag 'AC-COMP-002' {
        # With retry only, as C#'s IWhenEnabled<RetrySwitch>.
        $because = $Criteria['AC-COMP-002'].Failure
        $saga = New-SagaAwaitingPayment -Retry $true
        $saga.Handle([Saga.PowerShell.PaymentRejected]::new($Order, 'E7', 1)) |
            Should -Be ([Saga.PowerShell.RequestPayment]::new($Order, 2)) -Because $because
        $last = [Saga.PowerShell.PaymentRejected]::new($Order, 'E8', 2)
        $saga.Handle($last) | Should -Be ([Saga.PowerShell.ReleaseStock]::new($Order)) -Because $because
        $saga.Handle($last) | Should -BeNullOrEmpty -Because $because
        $saga.Handle([Saga.PowerShell.StockReleased]::new($Order)) |
            Should -Be ([Saga.PowerShell.OrderCancelled]::new($Order)) -Because $because
        $saga.Handle([Saga.PowerShell.StockReleased]::new($Order)) | Should -BeNullOrEmpty -Because $because
    }
}
