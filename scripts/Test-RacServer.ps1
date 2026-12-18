#requires -Version 7.0
<#
.SYNOPSIS
Starts rac lsp on the workspace, as the VS Code extension does, and measures how fast it follows unsaved text.
.DESCRIPTION
Waits for the first graph, then adds ISatisfies<REQ_004_Cancel_Unanswered_Payments> to FEAT_PAYMENT_RETRY in the text
of examples/Saga/Saga.Rac/Saga.Specification.cs that the editor would hold, without writing the file, and times how long
the edge takes to appear. Returns the times, graph size, diagnostic count and the server's working set after the edits.
.PARAMETER Rac
The rac to run: an executable, or rac.dll, which runs with dotnet. Defaults to the solution's build in src/RaC.Cli/bin.
.PARAMETER Framework
The framework whose build the server reads.
.PARAMETER Configuration
The build configuration.
.PARAMETER Target
rac to run the server in the rac container. Without it, the server runs on this computer and needs the .NET SDK.
.PARAMETER Repeat
How many times the edge is added and taken away. The first is the warm-up.
.PARAMETER Timeout
How long the first graph may take. A first start in the container builds the solution.
.EXAMPLE
./scripts/Test-RacServer.ps1
.EXAMPLE
./scripts/Test-RacServer.ps1 -Target rac -Rac .rac/bin/rac.exe
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$Rac,
    [ValidateSet('net10.0', 'net11.0')][string]$Framework,
    [ValidateSet('Debug', 'Release')][string]$Configuration,
    [ValidateSet('rac')][string]$Target,
    [ValidateRange(1, 20)][int]$Repeat,
    [TimeSpan]$Timeout
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-RacServer.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-RacServer @PSBoundParameters
