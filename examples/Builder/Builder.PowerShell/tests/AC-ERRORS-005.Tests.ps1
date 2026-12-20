using module Builder
using module ./Probes/Objects.psm1

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Builder.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'BUILDER' {
    It 'BUILDER:AC-ERRORS-005' -Tag 'AC-ERRORS-005' {
        $because = $Criteria['AC-ERRORS-005'].Failure
        $validation = [Builder.PowerShell.ValidationResult]::new()
        # Item is a class of this test's runspace: the threads take the type from it.
        $itemType = [Item]
        0..399 | ForEach-Object -ThrottleLimit 16 -Parallel {
            $member = [int][Math]::Floor($_ / 50)
            $number = $_ % 50
            $name = [Builder.PowerShell.MemberName]::new("M$member", $using:itemType)
            ($using:validation).AddError($name, [ArgumentException]::new("$member-$number"))
        }
        $merged = $validation.ToDataAnnotationsValidationResult()
        $messages = @(foreach ($member in 0..7) { foreach ($number in 0..49) { "$member-$number" } })
        Test-SameSet (Split-ErrorMessage $merged) $messages | Should -BeTrue -Because $because
        $members = @(foreach ($member in 0..7) { "$($itemType.FullName).M$member" })
        Test-SameSet @($merged.MemberNames) $members | Should -BeTrue -Because $because
    }
}
