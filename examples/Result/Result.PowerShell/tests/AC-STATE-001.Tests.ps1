using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-STATE-001' -Tag 'AC-STATE-001' {
        $because = $Criteria['AC-STATE-001'].Failure
        foreach ($T in $Kinds) {
            foreach ($E in $Kinds) {
                $validated = Get-ValidatedType $T
                $typed = Get-TypedType $T $E
                $all = @(
                    [Result.PowerShell.Result]::Success(), [Result.PowerShell.Result]::Failure(),
                    $validated::Success((Get-Sample $T)), $validated::Failure((Get-ValidationError)),
                    $typed::Success((Get-Sample $T)), $typed::Failure((Get-Sample $E))
                )
                @($all | Where-Object { $_ -isnot [Result.PowerShell.IResult] }).Count | Should -Be 0 -Because $because
                $all.IsSuccess -join ',' | Should -BeExactly 'True,False,True,False,True,False' -Because $because
                @($all | Where-Object { $_.IsFailure -eq $_.IsSuccess }).Count | Should -Be 0 -Because $because
            }
        }
    }
}
