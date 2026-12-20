# What the tests of the criteria share, as the specification's Samples class. Each test dot-sources this file in its
# BeforeAll.
#
# Result's types are C#, so the tests name them in full, such as [Result.PowerShell.Result[int]]: a using namespace of a
# test file does not reach its It blocks. A criterion holds for int and string values, so its test runs over $Kinds,
# with the generic types that Get-ValidatedType and Get-TypedType close. PowerShell takes the type arguments of a
# generic method as literals, such as Map[int], or infers them from a typed delegate, never from a script block: the
# tests type their callbacks with ConvertTo-Func where a type argument varies.
#
# A callback is a script block, which needs a runspace, so it must run on the test's thread. It does: Result's tasks
# are complete when they are awaited, or completed on that thread, and an await of a complete task goes on at once.
# Running there, a callback reads the variables of its test. It changes a list or a [ref] of the test, because a
# variable that it sets would be its own.

# The kinds of value of each type parameter, as the domains of the specification.
$Kinds = @([int], [string])

# The types that callbacks take or return, by a shorter name.
$ValidationResult = [System.ComponentModel.DataAnnotations.ValidationResult]
$ErrorList = [System.Collections.Generic.IReadOnlyList[System.ComponentModel.DataAnnotations.ValidationResult]]

function Get-Sample {
    # A value of a kind: 42, or "value-42".
    param([Parameter(Mandatory)][type] $Kind, [int] $Number = 42)
    if ($Kind -eq [int]) { $Number } else { "value-$Number" }
}

function Get-ValidationError {
    # A validation error: "error-1" about Member1.
    param([int] $Number = 1)
    [System.ComponentModel.DataAnnotations.ValidationResult]::new("error-$Number", [string[]] @("Member$Number"))
}

function Get-ValidatedType {
    # Result<T> for a kind of value.
    param([Parameter(Mandatory)][type] $Kind)
    [Result.PowerShell.Result`1].MakeGenericType($Kind)
}

function Get-TypedType {
    # Result<T, TError> for a kind of value and a kind of error.
    param([Parameter(Mandatory)][type] $Kind, [Parameter(Mandatory)][type] $ErrorKind)
    [Result.PowerShell.Result`2].MakeGenericType($Kind, $ErrorKind)
}

function Get-TaskType {
    # Task<T>, which an async callback returns.
    param([Parameter(Mandatory)][type] $Kind)
    [System.Threading.Tasks.Task`1].MakeGenericType($Kind)
}

function ConvertTo-Func {
    # A script block as a Func of these types, the last one being what it returns.
    param([Parameter(Mandatory)][type[]] $Type, [Parameter(Mandatory)][scriptblock] $ScriptBlock)
    $definition = switch ($Type.Count) {
        1 { [System.Func`1] }
        2 { [System.Func`2] }
        default { [System.Func`3] }
    }
    $ScriptBlock -as $definition.MakeGenericType($Type)
}

function ConvertTo-PendingResult {
    # A pending result whose task is complete, as Task.FromResult gives one in C#.
    param([Parameter(Mandatory)] $Result)
    $arguments = $Result.GetType().GetGenericArguments()
    $definition = if ($arguments.Count -eq 1) { [Result.PowerShell.PendingValidatedResult`1] } else { [Result.PowerShell.PendingTypedResult`2] }
    $pending = $definition.MakeGenericType($arguments)
    $pending::new([System.Threading.Tasks.Task]::FromResult($Result))
}

function Invoke-FromTry {
    # Result.FromTry, or FromTryAsync with -Async, for a kind of value, with InvalidOperationException as the error
    # that it expects. Its type arguments cannot be inferred, so each kind has its call.
    param([Parameter(Mandatory)][type] $Kind, [Parameter(Mandatory)][scriptblock] $Factory, [switch] $Async)
    if ($Kind -eq [int]) {
        if ($Async) { return [Result.PowerShell.Result]::FromTryAsync[int, InvalidOperationException]($Factory) }
        return [Result.PowerShell.Result]::FromTry[int, InvalidOperationException]($Factory)
    }
    if ($Async) { return [Result.PowerShell.Result]::FromTryAsync[string, InvalidOperationException]($Factory) }
    [Result.PowerShell.Result]::FromTry[string, InvalidOperationException]($Factory)
}

function Wait-Task {
    # What a task gives, as C#'s await, even a list.
    param([Parameter(Mandatory)][System.Threading.Tasks.Task] $Task)
    , $Task.GetAwaiter().GetResult()
}

function Find-Exception {
    # The exception itself among an exception and those inside it, or null. PowerShell wraps an exception that a method
    # or a script block throws in one of its own.
    param([Parameter(Mandatory)][Exception] $Exception, [Parameter(Mandatory)][Exception] $Expected)
    for ($current = $Exception; $current; $current = $current.InnerException) {
        if ([object]::ReferenceEquals($current, $Expected)) { return $current }
    }
    $null
}

function Test-SameSequence {
    # Two sequences with equal items, in the same order.
    param([AllowNull()][object[]] $Left, [AllowNull()][object[]] $Right)
    # A command that writes nothing passes null.
    if ($null -eq $Left) { $Left = @() }
    if ($null -eq $Right) { $Right = @() }
    if ($Left.Count -ne $Right.Count) { return $false }
    for ($index = 0; $index -lt $Left.Count; $index++) {
        if (-not [object]::Equals($Left[$index], $Right[$index])) { return $false }
    }
    $true
}

function Test-SameErrorList {
    # Validation errors compare by their message and their members, in order.
    param([AllowNull()][object[]] $Left, [AllowNull()][object[]] $Right)
    $describe = { param($errors) @($errors | ForEach-Object { "$($_.ErrorMessage)|$($_.MemberNames -join ',')" }) }
    Test-SameSequence (& $describe $Left) (& $describe $Right)
}

function Test-SameResult {
    # Two validated results with the same state, value or errors. Their lists of errors are distinct objects.
    param([Parameter(Mandatory)] $Left, [Parameter(Mandatory)] $Right)
    if ($Left.IsSuccess -ne $Right.IsSuccess) { return $false }
    if ($Left.IsSuccess) { return [object]::Equals($Left.Value, $Right.Value) }
    Test-SameErrorList $Left.ValidationResults $Right.ValidationResults
}
