using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-TAP-003' -Tag 'AC-TAP-003' {
        $because = $Criteria['AC-TAP-003'].Failure
        foreach ($T in $Kinds) {
            $validated = Get-ValidatedType $T
            foreach ($given in $validated::Success((Get-Sample $T)), $validated::Failure((Get-ValidationError))) {
                $sync = [System.Collections.Generic.List[object]]::new()
                $async = [System.Collections.Generic.List[object]]::new()
                $expected = $given.Tap({ param($v) $sync.Add($v) }).TapError({ param($e) $sync.Add($e.Count) })
                $tapped = $given.TapAsync({ param($v) $async.Add($v); [System.Threading.Tasks.Task]::CompletedTask }).Await()
                $actual = $tapped.TapErrorAsync({ param($e) $async.Add($e.Count); [System.Threading.Tasks.Task]::CompletedTask }).Await()
                (Test-SameResult $actual $expected) -and (Test-SameSequence $sync $async) | Should -BeTrue -Because $because
            }
            $typed = Get-TypedType $T ([string])
            foreach ($given in $typed::Success((Get-Sample $T)), $typed::Failure('e')) {
                $sync = [System.Collections.Generic.List[object]]::new()
                $async = [System.Collections.Generic.List[object]]::new()
                $expected = $given.Tap({ param($v) $sync.Add($v) }).TapError({ param($e) $sync.Add($e) })
                $tapped = $given.TapAsync({ param($v) $async.Add($v); [System.Threading.Tasks.Task]::CompletedTask }).Await()
                $actual = $tapped.TapErrorAsync({ param($e) $async.Add($e); [System.Threading.Tasks.Task]::CompletedTask }).Await()
                ($actual -eq $expected) -and (Test-SameSequence $sync $async) | Should -BeTrue -Because $because
            }
        }
    }
}
