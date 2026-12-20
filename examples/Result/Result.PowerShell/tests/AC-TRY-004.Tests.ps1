using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-TRY-004' -Tag 'AC-TRY-004' {
        # A task that fails later is one of a TaskCompletionSource, which the test fails after FromTryAsync awaits it.
        $because = $Criteria['AC-TRY-004'].Failure
        foreach ($T in $Kinds) {
            $value = Get-Sample $T
            $source = [System.Threading.Tasks.TaskCompletionSource`1].MakeGenericType($T)
            $wrapped = Wait-Task (Invoke-FromTry $T -Async { [System.Threading.Tasks.Task]::FromResult($value) })
            $wrapped | Should -Be ((Get-TypedType $T ([InvalidOperationException]))::Success($value)) -Because $because

            $thrown = [InvalidOperationException]::new('boom')
            $failed = $source::new()
            $failed.SetException($thrown)
            [object]::ReferenceEquals((Wait-Task (Invoke-FromTry $T -Async { $failed.Task })).Error, $thrown) | Should -BeTrue -Because $because

            $other = [ArgumentException]::new('unexpected')
            $later = $source::new()
            $pending = Invoke-FromTry $T -Async { $later.Task }
            $later.SetException($other)
            $caught = { Wait-Task $pending } | Should -Throw -PassThru -Because $because
            Find-Exception $caught.Exception $other | Should -Not -BeNullOrEmpty -Because $because
        }
    }
}
