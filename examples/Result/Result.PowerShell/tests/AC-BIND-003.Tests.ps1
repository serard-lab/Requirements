using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-BIND-003' -Tag 'AC-BIND-003' {
        $because = $Criteria['AC-BIND-003'].Failure
        foreach ($T in $Kinds) {
            $binder = ConvertTo-Func $T, ([Result.PowerShell.Result[int]]) {
                param($value)
                $text = "$value"
                if ($text.Length -gt 2) { [Result.PowerShell.Result[int]]::Success($text.Length) }
                else { [Result.PowerShell.Result[int]]::Failure((Get-ValidationError 3)) }
            }
            $typedBinder = ConvertTo-Func $T, ([Result.PowerShell.Result[int, string]]) {
                param($value)
                $text = "$value"
                if ($text.Length -gt 2) { [Result.PowerShell.Result[int, string]]::Success($text.Length) }
                else { [Result.PowerShell.Result[int, string]]::Failure('short') }
            }
            $asyncBinder = ConvertTo-Func $T, (Get-TaskType ([Result.PowerShell.Result[int]])) {
                param($value)
                [System.Threading.Tasks.Task]::FromResult($binder.Invoke($value))
            }
            $typedAsyncBinder = ConvertTo-Func $T, (Get-TaskType ([Result.PowerShell.Result[int, string]])) {
                param($value)
                [System.Threading.Tasks.Task]::FromResult($typedBinder.Invoke($value))
            }
            $validated = Get-ValidatedType $T
            foreach ($given in $validated::Success((Get-Sample $T 1)), $validated::Success((Get-Sample $T 1000)), $validated::Failure((Get-ValidationError))) {
                Test-SameResult ($given.Then($binder)) ($given.Bind($binder)) | Should -BeTrue -Because $because
                Test-SameResult ($given.ThenAsync($asyncBinder).Await()) ($given.Bind($binder)) | Should -BeTrue -Because $because
            }
            $typed = Get-TypedType $T ([string])
            foreach ($given in $typed::Success((Get-Sample $T 1)), $typed::Success((Get-Sample $T 1000)), $typed::Failure('e')) {
                $given.Then($typedBinder) | Should -Be ($given.Bind($typedBinder)) -Because $because
                $given.ThenAsync($typedAsyncBinder).Await() | Should -Be ($given.Bind($typedBinder)) -Because $because
            }
        }
    }
}
