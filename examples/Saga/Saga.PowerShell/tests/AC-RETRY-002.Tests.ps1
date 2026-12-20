using module Saga

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Saga.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'SAGA' {
    It 'SAGA:AC-RETRY-002' -Tag 'AC-RETRY-002' {
        # The switch controls the retry feature, so its checks run only where it is on.
        $because = $Criteria['AC-RETRY-002'].Failure
        $saga = New-SagaAwaitingPayment -Retry $true
        $saga.Handle([Saga.PowerShell.PaymentRejected]::new($Order, 'E7', 1)) |
            Should -Be ([Saga.PowerShell.RequestPayment]::new($Order, 2)) -Because $because
        $saga.Handle([Saga.PowerShell.PaymentRejected]::new($Order, 'E8', 1)) | Should -BeNullOrEmpty -Because $because
        $saga.Handle([Saga.PowerShell.PaymentRejected]::new($Order, 'E9', 2)) |
            Should -Be ([Saga.PowerShell.ReleaseStock]::new($Order)) -Because $because
        $saga.Handle([Saga.PowerShell.PaymentRejected]::new($Order, 'E10', 2)) | Should -BeNullOrEmpty -Because $because
    }
}
