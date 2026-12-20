using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-TRY-002' -Tag 'AC-TRY-002' {
        # PowerShell wraps what a script block throws, and FromTry finds the expected exception inside.
        $because = $Criteria['AC-TRY-002'].Failure
        foreach ($T in $Kinds) {
            $thrown = [InvalidOperationException]::new('boom')
            $failure = Invoke-FromTry $T { throw $thrown }
            ($failure.IsFailure -and [object]::ReferenceEquals($failure.Error, $thrown)) | Should -BeTrue -Because $because
            # A subclass of the expected exception is expected too.
            $subclass = [ObjectDisposedException]::new('gone')
            [object]::ReferenceEquals((Invoke-FromTry $T { throw $subclass }).Error, $subclass) | Should -BeTrue -Because $because
        }
    }
}
