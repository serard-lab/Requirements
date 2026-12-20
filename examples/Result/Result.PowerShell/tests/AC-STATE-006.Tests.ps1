using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-STATE-006' -Tag 'AC-STATE-006' {
        $because = $Criteria['AC-STATE-006'].Failure
        $success = [Result.PowerShell.Result[string]]::Success('hello')
        $failure = [Result.PowerShell.Result[string]]::Failure((Get-ValidationError))
        # C# reads in tasks of the thread pool, whose threads have no runspace to run a script block. Each parallel
        # read runs in a runspace of its own, on its own thread.
        $reads = 1..500 | ForEach-Object -ThrottleLimit 16 -Parallel {
            $success = $using:success
            $failure = $using:failure
            '{0}|{1}|{2}' -f $success.ValueOrThrow(), $failure.ValidationResults.Count, $success.Match[int]({ 1 }, { 2 })
        }
        @($reads).Count | Should -Be 500 -Because $because
        @($reads | Where-Object { $_ -cne 'hello|1|1' }).Count | Should -Be 0 -Because $because
    }
}
