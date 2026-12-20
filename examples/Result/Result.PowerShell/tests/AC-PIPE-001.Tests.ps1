using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-PIPE-001' -Tag 'AC-PIPE-001' {
        # A pending result has a MapAsync and a BindAsync for a callback that returns a value, and others for one that
        # returns a task. They differ only by the callback, so the callbacks are typed.
        $because = $Criteria['AC-PIPE-001'].Failure
        foreach ($T in $Kinds) {
            $mapper = ConvertTo-Func $T, ([int]) { param($value) "$value".Length }
            $asyncMapper = ConvertTo-Func $T, (Get-TaskType ([int])) { param($value) [System.Threading.Tasks.Task]::FromResult("$value".Length) }
            $binder = ConvertTo-Func $T, ([Result.PowerShell.Result[int]]) {
                param($value)
                if ("$value".Length -gt 2) { [Result.PowerShell.Result[int]]::Success(1) }
                else { [Result.PowerShell.Result[int]]::Failure((Get-ValidationError 3)) }
            }
            $asyncBinder = ConvertTo-Func $T, (Get-TaskType ([Result.PowerShell.Result[int]])) {
                param($value)
                [System.Threading.Tasks.Task]::FromResult($binder.Invoke($value))
            }
            $recovery = ConvertTo-Func $ErrorList, $T { param($errors) Get-Sample $T ($errors.Count + 10) }
            $validated = Get-ValidatedType $T
            foreach ($given in $validated::Success((Get-Sample $T 1)), $validated::Success((Get-Sample $T 1000)), $validated::Failure((Get-ValidationError))) {
                $pending = ConvertTo-PendingResult $given
                Test-SameResult ($pending.MapAsync($mapper).Await()) ($given.Map($mapper)) | Should -BeTrue -Because $because
                Test-SameResult ($pending.MapAsync($asyncMapper).Await()) ($given.Map($mapper)) | Should -BeTrue -Because $because
                Test-SameResult ($pending.BindAsync($binder).Await()) ($given.Bind($binder)) | Should -BeTrue -Because $because
                Test-SameResult ($pending.BindAsync($asyncBinder).Await()) ($given.Bind($binder)) | Should -BeTrue -Because $because
                Test-SameResult ($pending.ThenAsync($binder).Await()) ($given.Bind($binder)) | Should -BeTrue -Because $because
                Test-SameResult ($pending.RecoverAsync($recovery).Await()) ($given.Recover($recovery)) | Should -BeTrue -Because $because
                $sync = [System.Collections.Generic.List[object]]::new()
                $async = [System.Collections.Generic.List[object]]::new()
                $expected = $given.Tap({ param($v) $sync.Add($v) }).TapError({ param($e) $sync.Add($e.Count) })
                $actual = $pending.TapAsync({ param($v) $async.Add($v) }).TapErrorAsync({ param($e) $async.Add($e.Count) }).Await()
                (Test-SameResult $actual $expected) -and (Test-SameSequence $sync $async) | Should -BeTrue -Because $because
                $task = $pending.MatchAsync[string]({ param($v) "ok $v" }, { param($e) "failed $($e.Count)" })
                $matched = Wait-Task $task
                $matched | Should -BeExactly ($given.Match[string]({ param($v) "ok $v" }, { param($e) "failed $($e.Count)" })) -Because $because
            }
        }
    }
}
