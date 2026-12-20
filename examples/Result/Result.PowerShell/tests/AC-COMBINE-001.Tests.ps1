using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-COMBINE-001' -Tag 'AC-COMBINE-001' {
        # Combine's value is a ValueTuple, which -eq compares item by item.
        $because = $Criteria['AC-COMBINE-001'].Failure
        $plain = [Result.PowerShell.Result]
        $s = @(1..7 | ForEach-Object { [Result.PowerShell.Result[int]]::Success($_) })
        $pair = $plain::Combine($s[0], [Result.PowerShell.Result[string]]::Success('two'))
        ($pair.IsSuccess -and $pair.Value -eq [ValueTuple]::Create(1, 'two')) | Should -BeTrue -Because $because
        $plain::Combine($s[0], $s[1], $s[2]).Value -eq [ValueTuple]::Create(1, 2, 3) | Should -BeTrue -Because $because
        $plain::Combine($s[0], $s[1], $s[2], $s[3]).Value -eq [ValueTuple]::Create(1, 2, 3, 4) | Should -BeTrue -Because $because
        $plain::Combine($s[0], $s[1], $s[2], $s[3], $s[4]).Value -eq [ValueTuple]::Create(1, 2, 3, 4, 5) | Should -BeTrue -Because $because
        $plain::Combine($s[0], $s[1], $s[2], $s[3], $s[4], $s[5]).Value -eq [ValueTuple]::Create(1, 2, 3, 4, 5, 6) | Should -BeTrue -Because $because
        $plain::Combine($s[0], $s[1], $s[2], $s[3], $s[4], $s[5], $s[6]).Value -eq [ValueTuple]::Create(1, 2, 3, 4, 5, 6, 7) |
            Should -BeTrue -Because $because
    }
}
