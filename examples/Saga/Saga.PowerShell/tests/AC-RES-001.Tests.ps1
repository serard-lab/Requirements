using module Saga

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Saga.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'SAGA' {
    It 'SAGA:AC-RES-001' -Tag 'AC-RES-001' {
        $because = $Criteria['AC-RES-001'].Failure
        foreach ($retry in $Scopes) {
            $saga = New-OrderSaga -Retry $retry
            $placed = [Saga.PowerShell.OrderPlaced]::new($Order, 'E1')
            $saga.Handle($placed) | Should -Be ([Saga.PowerShell.ReserveStock]::new($Order)) -Because $because
            $saga.Handle($placed) | Should -BeNullOrEmpty -Because $because
        }
    }
}
