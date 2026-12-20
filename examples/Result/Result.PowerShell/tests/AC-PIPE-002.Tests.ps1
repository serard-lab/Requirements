using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-PIPE-002' -Tag 'AC-PIPE-002' {
        # A pending result has a MapAsync and a BindAsync for a callback that returns a value, and others for one that
        # returns a task. They differ only by the callback, so the callbacks are typed.
        $because = $Criteria['AC-PIPE-002'].Failure
        foreach ($T in $Kinds) {
            $mapper = ConvertTo-Func $T, ([int]) { param($value) "$value".Length }
            $asyncMapper = ConvertTo-Func $T, (Get-TaskType ([int])) { param($value) [System.Threading.Tasks.Task]::FromResult("$value".Length) }
            $binder = ConvertTo-Func $T, ([Result.PowerShell.Result[int, string]]) {
                param($value)
                if ("$value".Length -gt 2) { [Result.PowerShell.Result[int, string]]::Success(1) }
                else { [Result.PowerShell.Result[int, string]]::Failure('short') }
            }
            $asyncBinder = ConvertTo-Func $T, (Get-TaskType ([Result.PowerShell.Result[int, string]])) {
                param($value)
                [System.Threading.Tasks.Task]::FromResult($binder.Invoke($value))
            }
            $recovery = ConvertTo-Func ([string]), $T { param($e) Get-Sample $T ($e.Length + 10) }
            $typed = Get-TypedType $T ([string])
            foreach ($given in $typed::Success((Get-Sample $T 1)), $typed::Success((Get-Sample $T 1000)), $typed::Failure('e')) {
                $pending = ConvertTo-PendingResult $given
                $pending.MapAsync($mapper).Await() | Should -Be ($given.Map($mapper)) -Because $because
                $pending.MapAsync($asyncMapper).Await() | Should -Be ($given.Map($mapper)) -Because $because
                $pending.BindAsync($binder).Await() | Should -Be ($given.Bind($binder)) -Because $because
                $pending.BindAsync($asyncBinder).Await() | Should -Be ($given.Bind($binder)) -Because $because
                $pending.ThenAsync($binder).Await() | Should -Be ($given.Bind($binder)) -Because $because
                $pending.RecoverAsync($recovery).Await() | Should -Be ($given.Recover($recovery)) -Because $because
                $sync = [System.Collections.Generic.List[object]]::new()
                $async = [System.Collections.Generic.List[object]]::new()
                $expected = $given.Tap({ param($v) $sync.Add($v) }).TapError({ param($e) $sync.Add($e) })
                $actual = $pending.TapAsync({ param($v) $async.Add($v) }).TapErrorAsync({ param($e) $async.Add($e) }).Await()
                ($actual -eq $expected) -and (Test-SameSequence $sync $async) | Should -BeTrue -Because $because
                $task = $pending.MatchAsync[string]({ param($v) "ok $v" }, { param($e) "failed $e" })
                $matched = Wait-Task $task
                $matched | Should -BeExactly ($given.Match[string]({ param($v) "ok $v" }, { param($e) "failed $e" })) -Because $because
            }
        }
    }
}
