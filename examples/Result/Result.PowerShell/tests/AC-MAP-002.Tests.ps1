using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MAP-002' -Tag 'AC-MAP-002' {
        $because = $Criteria['AC-MAP-002'].Failure
        foreach ($U in $Kinds) {
            foreach ($E in $Kinds) {
                $calls = [ref] 0
                $mapper = ConvertTo-Func ([string]), $U { $calls.Value++; Get-Sample $U }
                $validationError = Get-ValidationError
                $validated = [Result.PowerShell.Result[string]]::Failure($validationError).Map($mapper)
                ($validated.IsFailure -and (Test-SameErrorList $validated.ValidationResults @($validationError))) | Should -BeTrue -Because $because
                $typedError = Get-Sample $E
                $typed = (Get-TypedType ([string]) $E)::Failure($typedError).Map($mapper)
                $typed | Should -Be ((Get-TypedType $U $E)::Failure($typedError)) -Because $because
                $calls.Value | Should -Be 0 -Because $because
            }
        }
    }
}
