# What the tests of the criteria share, as the specification's Samples class. Each test dot-sources this file in its
# BeforeAll.
#
# Builder's types are C#, so the tests name them in full, such as [Builder.PowerShell.Reference[string]]: a using
# namespace of a test file does not reach its It blocks. The PowerShell classes do: the builders that the criteria
# write by hand, in Probes/Probes.psm1, and those that Update-Builder writes, in Targets/Targets.Builders.g.psm1, come
# from the using module lines of each test file.
#
# A hook of a PowerShell builder is a method of its class. C# may call it on any thread: it runs through the runspace
# of its class, one call at a time. A script block runs only on a thread that has a runspace, so the checks that C#
# runs on threads of the pool run on those of ForEach-Object -Parallel.

# The kinds of value of each type parameter, as the domains of the specification.
$Kinds = @([int], [string])

function Get-Sample {
    # A value of a kind, as Samples.Of: 42, or "value-42".
    param([Parameter(Mandatory)][type] $Kind, [int] $Number = 42)
    if ($Kind -eq [int]) { $Number } else { "value-$Number" }
}

function Get-ReferenceType {
    # Reference<T> for a kind of value.
    param([Parameter(Mandatory)][type] $Kind)
    [Builder.PowerShell.Reference`1].MakeGenericType($Kind)
}

function Get-DefaultValue {
    # The default value of a kind, as C#'s default: 0, or null.
    param([Parameter(Mandatory)][type] $Kind)
    if ($Kind.IsValueType) { [Activator]::CreateInstance($Kind) } else { $null }
}

function Wait-Task {
    # What a task gives, as C#'s await, even a list.
    param([Parameter(Mandatory)][System.Threading.Tasks.Task] $Task)
    , $Task.GetAwaiter().GetResult()
}

function Get-Thrown {
    # The exception of a type that a script block throws, or null. PowerShell wraps an exception that a method throws
    # in one of its own, so the exception may be inside another.
    param([Parameter(Mandatory)][type] $Type, [Parameter(Mandatory)][scriptblock] $ScriptBlock)
    try {
        $null = & $ScriptBlock
    } catch {
        for ($current = $_.Exception; $current; $current = $current.InnerException) {
            if ($current -is $Type) { return $current }
        }
    }
    $null
}

function Split-ErrorMessage {
    # The messages of a validation error, which joins them with "; ".
    param([Parameter(Mandatory)][System.ComponentModel.DataAnnotations.ValidationResult] $ValidationError)
    , [string[]] ($ValidationError.ErrorMessage -split '; ')
}

function Test-SameSequence {
    # Two sequences with equal items, in the same order. Strings compare with their case, as in C#.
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

function Test-SameObject {
    # Two sequences of the same objects, in the same order: an equal object is another object.
    param([AllowNull()][object[]] $Left, [AllowNull()][object[]] $Right)
    if ($null -eq $Left) { $Left = @() }
    if ($null -eq $Right) { $Right = @() }
    if ($Left.Count -ne $Right.Count) { return $false }
    for ($index = 0; $index -lt $Left.Count; $index++) {
        if (-not [object]::ReferenceEquals($Left[$index], $Right[$index])) { return $false }
    }
    $true
}

function Test-SameSet {
    # The same strings, in any order: a validation does not order its members.
    param([AllowNull()][string[]] $Actual, [AllowNull()][string[]] $Expected)
    if ($null -eq $Actual) { $Actual = @() }
    if ($null -eq $Expected) { $Expected = @() }
    $left = [string[]] $Actual.Clone()
    $right = [string[]] $Expected.Clone()
    [Array]::Sort($left, [StringComparer]::Ordinal)
    [Array]::Sort($right, [StringComparer]::Ordinal)
    Test-SameSequence $left $right
}
