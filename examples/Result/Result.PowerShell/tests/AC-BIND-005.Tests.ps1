using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-BIND-005' -Tag 'AC-BIND-005' {
        $because = $Criteria['AC-BIND-005'].Failure
        foreach ($T in $Kinds) {
            $validated = Get-ValidatedType $T
            $f = ConvertTo-Func $T, ([Result.PowerShell.Result[string]]) {
                param($x)
                if ("$x".Length % 2 -eq 0) { [Result.PowerShell.Result[string]]::Success("f$x") }
                else { [Result.PowerShell.Result[string]]::Failure((Get-ValidationError 5)) }
            }
            $g = ConvertTo-Func ([string]), ([Result.PowerShell.Result[int]]) {
                param($y)
                if ($y.Length -gt 3) { [Result.PowerShell.Result[int]]::Success($y.Length) }
                else { [Result.PowerShell.Result[int]]::Failure((Get-ValidationError 6)) }
            }
            $unit = ConvertTo-Func $T, $validated { param($x) $validated::Success($x) }
            $fThenG = ConvertTo-Func $T, ([Result.PowerShell.Result[int]]) { param($x) $f.Invoke($x).Bind($g) }
            foreach ($number in 1, 10, 100, 1000) {
                $value = Get-Sample $T $number
                Test-SameResult ($validated::Success($value).Bind($f)) ($f.Invoke($value)) | Should -BeTrue -Because $because
            }
            foreach ($r in $validated::Success((Get-Sample $T 1)), $validated::Success((Get-Sample $T 10)), $validated::Failure((Get-ValidationError))) {
                Test-SameResult ($r.Bind($unit)) $r | Should -BeTrue -Because $because
                Test-SameResult ($r.Bind($f).Bind($g)) ($r.Bind($fThenG)) | Should -BeTrue -Because $because
            }

            $typed = Get-TypedType $T ([string])
            $typedF = ConvertTo-Func $T, ([Result.PowerShell.Result[string, string]]) {
                param($x)
                if ("$x".Length % 2 -eq 0) { [Result.PowerShell.Result[string, string]]::Success("f$x") }
                else { [Result.PowerShell.Result[string, string]]::Failure('odd') }
            }
            $typedG = ConvertTo-Func ([string]), ([Result.PowerShell.Result[int, string]]) {
                param($y)
                if ($y.Length -gt 3) { [Result.PowerShell.Result[int, string]]::Success($y.Length) }
                else { [Result.PowerShell.Result[int, string]]::Failure('short') }
            }
            $typedUnit = ConvertTo-Func $T, $typed { param($x) $typed::Success($x) }
            $typedFThenG = ConvertTo-Func $T, ([Result.PowerShell.Result[int, string]]) { param($x) $typedF.Invoke($x).Bind($typedG) }
            foreach ($number in 1, 10, 100, 1000) {
                $value = Get-Sample $T $number
                $typed::Success($value).Bind($typedF) | Should -Be ($typedF.Invoke($value)) -Because $because
            }
            foreach ($r in $typed::Success((Get-Sample $T 1)), $typed::Success((Get-Sample $T 10)), $typed::Failure('e')) {
                $r.Bind($typedUnit) | Should -Be $r -Because $because
                $r.Bind($typedF).Bind($typedG) | Should -Be ($r.Bind($typedFThenG)) -Because $because
            }
        }
    }
}
