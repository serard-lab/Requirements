using module Builder
using module ./Probes/Objects.psm1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-ERRORS-002' -Tag 'AC-ERRORS-002' {
        $because = $Criteria['AC-ERRORS-002'].Failure
        $item = [Item].FullName
        $name = [Builder.PowerShell.MemberName]::new('Name', [Item])
        $size = [Builder.PowerShell.MemberName]::new('Size', [Item])
        $validation = [Builder.PowerShell.ValidationResult]::new()
        $validation.AddError($name, [ArgumentException]::new('a'))
        # AddErrors skips the null exceptions of a list.
        $validation.AddErrors($name, [Exception[]] @([ArgumentException]::new('b'), $null, [InvalidOperationException]::new('c')))
        $validation.IsSuccess | Should -BeFalse -Because $because
        $one = $validation.ToDataAnnotationsValidationResult()
        $one.ErrorMessage | Should -BeExactly 'a; b; c' -Because $because
        Test-SameSequence @($one.MemberNames) @("$item.Name") | Should -BeTrue -Because $because

        # The pairs of C# are value tuples, which PowerShell makes by their type.
        $pair = [System.ValueTuple[Builder.PowerShell.MemberName, Exception]]
        $validation.AddErrors([System.ValueTuple[Builder.PowerShell.MemberName, Exception][]] @(
                $pair::new($size, [ArgumentException]::new('d')),
                $pair::new($name, [ArgumentException]::new('e'))))
        $both = $validation.ToDataAnnotationsValidationResult()
        Test-SameSet (Split-ErrorMessage $both) @('a', 'b', 'c', 'd', 'e') | Should -BeTrue -Because $because
        Test-SameSet @($both.MemberNames) @("$item.Name", "$item.Size") | Should -BeTrue -Because $because
        # Each member keeps its messages in order.
        $both.ErrorMessage.Contains('a; b; c; e', [StringComparison]::Ordinal) | Should -BeTrue -Because $because
    }
}
