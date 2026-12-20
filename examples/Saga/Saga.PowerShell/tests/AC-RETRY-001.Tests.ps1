using module Saga

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Saga.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'SAGA' {
    It 'SAGA:AC-RETRY-001' -Tag 'AC-RETRY-001' {
        # The switch controls the retry feature, so its checks run only where it is on.
        $because = $Criteria['AC-RETRY-001'].Failure
        $saga = New-SagaAwaitingPayment -Retry $true
        $first = [Saga.PowerShell.PaymentRejected]::new($Order, 'E7', 1)
        $saga.Handle($first) | Should -Be ([Saga.PowerShell.RequestPayment]::new($Order, 2)) -Because $because
        $saga.Handle($first) | Should -BeNullOrEmpty -Because $because
    }
}
