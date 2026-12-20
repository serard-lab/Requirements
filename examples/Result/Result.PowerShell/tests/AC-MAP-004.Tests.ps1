using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MAP-004' -Tag 'AC-MAP-004' {
        $because = $Criteria['AC-MAP-004'].Failure
        foreach ($T in $Kinds) {
            foreach ($U in $Kinds) {
                foreach ($V in $Kinds) {
                    $identity = ConvertTo-Func $T, $T { param($x) $x }
                    $f = ConvertTo-Func $T, $U { param($x) Get-Sample $U ("$x".Length + 1) }
                    $g = ConvertTo-Func $U, $V { param($y) Get-Sample $V ("$y".Length + 2) }
                    $composed = ConvertTo-Func $T, $V { param($x) $g.Invoke($f.Invoke($x)) }
                    $validated = Get-ValidatedType $T
                    foreach ($r in $validated::Success((Get-Sample $T)), $validated::Failure((Get-ValidationError))) {
                        Test-SameResult ($r.Map($identity)) $r | Should -BeTrue -Because $because
                        Test-SameResult ($r.Map($f).Map($g)) ($r.Map($composed)) | Should -BeTrue -Because $because
                    }
                    $typed = Get-TypedType $T ([string])
                    foreach ($r in $typed::Success((Get-Sample $T)), $typed::Failure('e')) {
                        $r.Map($identity) | Should -Be $r -Because $because
                        $r.Map($f).Map($g) | Should -Be ($r.Map($composed)) -Because $because
                    }
                }
            }
        }
    }
}
