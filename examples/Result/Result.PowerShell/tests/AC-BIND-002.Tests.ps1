using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-BIND-002' -Tag 'AC-BIND-002' {
        $because = $Criteria['AC-BIND-002'].Failure
        foreach ($U in $Kinds) {
            foreach ($E in $Kinds) {
                $calls = [ref] 0
                $validationError = Get-ValidationError
                $validatedU = Get-ValidatedType $U
                $binder = ConvertTo-Func ([string]), $validatedU { $calls.Value++; $validatedU::Success((Get-Sample $U)) }
                $validated = [Result.PowerShell.Result[string]]::Failure($validationError).Bind($binder)
                ($validated.IsFailure -and (Test-SameErrorList $validated.ValidationResults @($validationError))) | Should -BeTrue -Because $because
                $typedError = Get-Sample $E
                $typedU = Get-TypedType $U $E
                $typedBinder = ConvertTo-Func ([string]), $typedU { $calls.Value++; $typedU::Success((Get-Sample $U)) }
                (Get-TypedType ([string]) $E)::Failure($typedError).Bind($typedBinder) | Should -Be ($typedU::Failure($typedError)) -Because $because
                $calls.Value | Should -Be 0 -Because $because
            }
        }
    }
}
