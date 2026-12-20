using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-COMBINE-003' -Tag 'AC-COMBINE-003' {
        $because = $Criteria['AC-COMBINE-003'].Failure
        $merged = [Result.PowerShell.Result]::Combine(
            [Result.PowerShell.Result[int]]::Failure((Get-ValidationError 1)),
            [Result.PowerShell.Result[string]]::Failure((Get-ValidationError 2)))
        $expected = @((Get-ValidationError 1), (Get-ValidationError 2))
        $mapped = $merged.Map[int]({ param($pair) $pair.Item1 })
        Test-SameErrorList $mapped.ValidationResults $expected | Should -BeTrue -Because $because
        $bound = $merged.Bind[int]({ param($pair) [Result.PowerShell.Result[int]]::Success($pair.Item1) })
        Test-SameErrorList $bound.ValidationResults $expected | Should -BeTrue -Because $because
        $seen = [System.Collections.Generic.List[object]]::new()
        $null = $merged.Recover({ param($errors) $seen.Add($errors); [ValueTuple]::Create(0, '') })
        $null = $merged.TapError({ param($errors) $seen.Add($errors) })
        $null = $merged.ValueOrElse({ param($errors) $seen.Add($errors); [ValueTuple]::Create(0, '') })
        $seen.Count | Should -Be 3 -Because $because
        foreach ($errors in $seen) { Test-SameErrorList $errors $expected | Should -BeTrue -Because $because }
    }
}
