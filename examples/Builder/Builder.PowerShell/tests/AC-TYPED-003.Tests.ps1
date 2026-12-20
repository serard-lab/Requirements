using module Builder
using module ./Probes/Objects.psm1
using module ./Probes/Probes.psd1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-TYPED-003' -Tag 'AC-TYPED-003' {
        $because = $Criteria['AC-TYPED-003'].Failure
        $validation = [Builder.PowerShell.ValidationResult]::new()
        $validation.AddError([Builder.PowerShell.MemberName]::new('Name', [Item]), [ArgumentException]::new('invalid'))
        $validated = [Result.PowerShell.Result[Builder.PowerShell.ValidationResult]]::Success($validation)
        $exception = [TypedProbeBuilder]::new().UntypedException($validated)
        $exception | Should -BeOfType ([InvalidOperationException]) -Because $because
        $exception.Message | Should -BeExactly 'invalid' -Because $because
    }
}
