function Get-RacSampleGreeting {
    <#
    .SYNOPSIS
    Greets someone by name. A sample product that another one uses.
    #>
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)][string]$Name)
    "Hello, $Name"
}
