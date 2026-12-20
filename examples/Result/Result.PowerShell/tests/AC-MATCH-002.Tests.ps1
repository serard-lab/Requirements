using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MATCH-002' -Tag 'AC-MATCH-002' {
        $because = $Criteria['AC-MATCH-002'].Failure
        $plain = [Result.PowerShell.Result]
        $matched = $plain::Success().MatchAsync[object]({ [System.Threading.Tasks.Task]::FromResult[object]('success') }, { [System.Threading.Tasks.Task]::FromResult[object]('failure') })
        Wait-Task $matched | Should -BeExactly 'success' -Because $because
        $matched = $plain::Failure().MatchAsync[object]({ [System.Threading.Tasks.Task]::FromResult[object]('success') }, { [System.Threading.Tasks.Task]::FromResult[object]('failure') })
        Wait-Task $matched | Should -BeExactly 'failure' -Because $because

        foreach ($T in $Kinds) {
            foreach ($E in $Kinds) {
                $value = Get-Sample $T
                $matched = (Get-ValidatedType $T)::Success($value).MatchAsync[object](
                    { param($v) [System.Threading.Tasks.Task]::FromResult[object]($v) },
                    { [System.Threading.Tasks.Task]::FromResult[object]('failure') })
                [object]::Equals((Wait-Task $matched), $value) | Should -BeTrue -Because $because
                $validationError = Get-ValidationError
                $matched = (Get-ValidatedType $T)::Failure($validationError).MatchAsync[object](
                    { [System.Threading.Tasks.Task]::FromResult[object]('success') },
                    { param($errors) [System.Threading.Tasks.Task]::FromResult[object]($errors) })
                $received = Wait-Task $matched
                ($received -is $ErrorList -and (Test-SameErrorList $received @($validationError))) | Should -BeTrue -Because $because

                $matched = (Get-TypedType $T $E)::Success($value).MatchAsync[object](
                    { param($v) [System.Threading.Tasks.Task]::FromResult[object]($v) },
                    { [System.Threading.Tasks.Task]::FromResult[object]('failure') })
                [object]::Equals((Wait-Task $matched), $value) | Should -BeTrue -Because $because
                $typedError = Get-Sample $E
                $matched = (Get-TypedType $T $E)::Failure($typedError).MatchAsync[object](
                    { [System.Threading.Tasks.Task]::FromResult[object]('success') },
                    { param($e) [System.Threading.Tasks.Task]::FromResult[object]($e) })
                [object]::Equals((Wait-Task $matched), $typedError) | Should -BeTrue -Because $because
            }
        }
    }
}
