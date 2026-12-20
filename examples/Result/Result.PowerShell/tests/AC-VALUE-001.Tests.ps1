using module Result

BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
    . (Join-Path $PSScriptRoot 'Samples.ps1')
}

Describe 'RESULT' {
    It 'RESULT:AC-VALUE-001' -Tag 'AC-VALUE-001' {
        # PowerShell wraps the exception that a method throws in a MethodInvocationException: the C# exception is the
        # inner one.
        $because = $Criteria['AC-VALUE-001'].Failure
        foreach ($T in $Kinds) {
            $value = Get-Sample $T
            [object]::Equals((Get-ValidatedType $T)::Success($value).ValueOrThrow(), $value) | Should -BeTrue -Because $because
            [object]::Equals((Get-TypedType $T ([string]))::Success($value).ValueOrThrow(), $value) | Should -BeTrue -Because $because
            $failure = (Get-ValidatedType $T)::Failure((Get-ValidationError))
            $thrown = { $failure.ValueOrThrow() } | Should -Throw -PassThru -Because $because
            $thrown.Exception.InnerException | Should -BeOfType ([InvalidOperationException]) -Because $because
            # The message of a typed failure names its error.
            $boom = [InvalidOperationException]::new('boom')
            $typedFailure = (Get-TypedType $T ([InvalidOperationException]))::Failure($boom)
            $thrown = { $typedFailure.ValueOrThrow() } | Should -Throw -PassThru -Because $because
            $thrown.Exception.InnerException | Should -BeOfType ([InvalidOperationException]) -Because $because
            $thrown.Exception.InnerException.Message.Contains($boom.ToString()) | Should -BeTrue -Because $because
        }
    }
}
