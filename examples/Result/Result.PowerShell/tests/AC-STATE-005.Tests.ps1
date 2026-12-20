using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-STATE-005' -Tag 'AC-STATE-005' {
        # Results are records, so -eq compares them by value, as C#'s ==.
        $because = $Criteria['AC-STATE-005'].Failure
        $plain = [Result.PowerShell.Result]
        ($plain::Success() -eq $plain::Success() -and $plain::Failure() -eq $plain::Failure()) | Should -BeTrue -Because $because
        $plain::Success() -ne $plain::Failure() | Should -BeTrue -Because $because
        $plain::Success().GetHashCode() | Should -Be ($plain::Success().GetHashCode()) -Because $because
        $set = [System.Collections.Generic.HashSet[Result.PowerShell.Result]]::new()
        foreach ($result in $plain::Success(), $plain::Failure(), $plain::Success()) { $null = $set.Add($result) }
        $set.Count | Should -Be 2 -Because $because

        foreach ($T in $Kinds) {
            $typed = Get-TypedType $T ([string])
            $typed::Success((Get-Sample $T 1)) -eq $typed::Success((Get-Sample $T 1)) | Should -BeTrue -Because $because
            $typed::Success((Get-Sample $T 1)) -ne $typed::Success((Get-Sample $T 2)) | Should -BeTrue -Because $because
            $typed::Failure('e') -eq $typed::Failure('e') | Should -BeTrue -Because $because
            $typed::Failure('e1') -ne $typed::Failure('e2') | Should -BeTrue -Because $because
            $typed::Success((Get-Sample $T 1)) -ne $typed::Failure('e') | Should -BeTrue -Because $because
            $typed::Success((Get-Sample $T 1)).GetHashCode() | Should -Be ($typed::Success((Get-Sample $T 1)).GetHashCode()) -Because $because
        }
    }
}
