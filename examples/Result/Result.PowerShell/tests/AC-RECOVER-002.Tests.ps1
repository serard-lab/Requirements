using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-RECOVER-002' -Tag 'AC-RECOVER-002' {
        $because = $Criteria['AC-RECOVER-002'].Failure
        foreach ($T in $Kinds) {
            $recovery = { param($errors) Get-Sample $T ($errors.Count + 10) }
            $asyncRecovery = { param($errors) [System.Threading.Tasks.Task]::FromResult((Get-Sample $T ($errors.Count + 10))) }
            $validated = Get-ValidatedType $T
            foreach ($given in $validated::Success((Get-Sample $T)), $validated::Failure((Get-ValidationError))) {
                Test-SameResult ($given.RecoverAsync($asyncRecovery).Await()) ($given.Recover($recovery)) | Should -BeTrue -Because $because
            }
            $typedRecovery = { param($e) Get-Sample $T ($e.Length + 10) }
            $typedAsyncRecovery = { param($e) [System.Threading.Tasks.Task]::FromResult((Get-Sample $T ($e.Length + 10))) }
            $typed = Get-TypedType $T ([string])
            foreach ($given in $typed::Success((Get-Sample $T)), $typed::Failure('e')) {
                $given.RecoverAsync($typedAsyncRecovery).Await() | Should -Be ($given.Recover($typedRecovery)) -Because $because
            }
        }
    }
}
