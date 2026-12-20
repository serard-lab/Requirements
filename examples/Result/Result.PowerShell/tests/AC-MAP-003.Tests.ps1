using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MAP-003' -Tag 'AC-MAP-003' {
        $because = $Criteria['AC-MAP-003'].Failure
        foreach ($T in $Kinds) {
            foreach ($U in $Kinds) {
                $mapper = ConvertTo-Func $T, $U { param($value) Get-Sample $U ("$value".Length) }
                $asyncMapper = ConvertTo-Func $T, (Get-TaskType $U) { param($value) [System.Threading.Tasks.Task]::FromResult($mapper.Invoke($value)) }
                $validated = Get-ValidatedType $T
                foreach ($given in $validated::Success((Get-Sample $T)), $validated::Failure((Get-ValidationError))) {
                    Test-SameResult ($given.MapAsync($asyncMapper).Await()) ($given.Map($mapper)) | Should -BeTrue -Because $because
                }
                $typed = Get-TypedType $T ([string])
                foreach ($given in $typed::Success((Get-Sample $T)), $typed::Failure('e')) {
                    $given.MapAsync($asyncMapper).Await() | Should -Be ($given.Map($mapper)) -Because $because
                }
            }
        }
    }
}
