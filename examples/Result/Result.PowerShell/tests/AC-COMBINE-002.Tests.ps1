using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-COMBINE-002' -Tag 'AC-COMBINE-002' {
        # Every pattern of failures for each arity: the errors are those of the failed inputs, in the order of the inputs.
        $because = $Criteria['AC-COMBINE-002'].Failure
        $plain = [Result.PowerShell.Result]
        for ($arity = 2; $arity -le 7; $arity++) {
            for ($pattern = 1; $pattern -lt (1 -shl $arity); $pattern++) {
                $inputs = @(for ($index = 0; $index -lt $arity; $index++) {
                        if ($pattern -band (1 -shl $index)) { [Result.PowerShell.Result[int]]::Failure((Get-ValidationError ($index + 1))) }
                        else { [Result.PowerShell.Result[int]]::Success($index) }
                    })
                $combined = switch ($arity) {
                    2 { $plain::Combine($inputs[0], $inputs[1]) }
                    3 { $plain::Combine($inputs[0], $inputs[1], $inputs[2]) }
                    4 { $plain::Combine($inputs[0], $inputs[1], $inputs[2], $inputs[3]) }
                    5 { $plain::Combine($inputs[0], $inputs[1], $inputs[2], $inputs[3], $inputs[4]) }
                    6 { $plain::Combine($inputs[0], $inputs[1], $inputs[2], $inputs[3], $inputs[4], $inputs[5]) }
                    default { $plain::Combine($inputs[0], $inputs[1], $inputs[2], $inputs[3], $inputs[4], $inputs[5], $inputs[6]) }
                }
                $expected = @($inputs | ForEach-Object { $_.ValidationResults })
                Test-SameErrorList $combined.ValidationResults $expected | Should -BeTrue -Because $because
            }
        }
        $first = $plain::Combine([Result.PowerShell.Result[int]]::Failure((Get-ValidationError 1)), [Result.PowerShell.Result[int]]::Failure((Get-ValidationError 2)))
        ($first.IsFailure -and (Test-SameErrorList @($first.ValidationResult) @(Get-ValidationError 1))) | Should -BeTrue -Because $because
    }
}
