function Get-RacSampleWelcome {
    <#
    .SYNOPSIS
    Greets someone, loudly. A sample product that takes another one from the local registry.
    #>
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)][string]$Name)
    (Get-RacSampleGreeting -Name $Name) + '!'
}
