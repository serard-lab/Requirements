using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-TRY-003' -Tag 'AC-TRY-003' {
        # The exception goes through, inside those that PowerShell wraps it in.
        $because = $Criteria['AC-TRY-003'].Failure
        foreach ($T in $Kinds) {
            $thrown = [ArgumentException]::new('unexpected')
            $caught = { Invoke-FromTry $T { throw $thrown } } | Should -Throw -PassThru -Because $because
            Find-Exception $caught.Exception $thrown | Should -Not -BeNullOrEmpty -Because $because
        }
    }
}
