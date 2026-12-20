using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-BIND-001' -Tag 'AC-BIND-001' {
        $because = $Criteria['AC-BIND-001'].Failure
        foreach ($T in $Kinds) {
            foreach ($U in $Kinds) {
                $value = Get-Sample $T
                $validatedU = Get-ValidatedType $U
                $next = $validatedU::Success((Get-Sample $U 7))
                $stop = $validatedU::Failure((Get-ValidationError 2))
                $success = (Get-ValidatedType $T)::Success($value)
                Test-SameResult ($success.Bind((ConvertTo-Func $T, $validatedU { $next }))) $next | Should -BeTrue -Because $because
                Test-SameResult ($success.Bind((ConvertTo-Func $T, $validatedU { $stop }))) $stop | Should -BeTrue -Because $because
                $received = [System.Collections.Generic.List[object]]::new()
                $null = $success.Bind((ConvertTo-Func $T, $validatedU { param($x) $received.Add($x); $next }))
                Test-SameSequence $received @($value) | Should -BeTrue -Because $because

                $typedU = Get-TypedType $U ([string])
                $typed = (Get-TypedType $T ([string]))::Success($value)
                $typed.Bind((ConvertTo-Func $T, $typedU { $typedU::Success((Get-Sample $U 7)) })) |
                    Should -Be ($typedU::Success((Get-Sample $U 7))) -Because $because
                $typed.Bind((ConvertTo-Func $T, $typedU { $typedU::Failure('stop') })) | Should -Be ($typedU::Failure('stop')) -Because $because
            }
        }
    }
}
