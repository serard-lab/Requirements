#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'ContainerEngine.psm1') -ErrorAction Stop

# The consumer: a project that knows nothing of this repository. It references RaC.Compiler alone, so RaC.Sdk, RaC.Graph,
# RaC.Frontend and Roslyn must come as the dependencies that the package declares.
$consumerProject = @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFrameworks>{FRAMEWORKS}</TargetFrameworks>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="RaC.Compiler" Version="{VERSION}" />
  </ItemGroup>
</Project>
'@

# RaC.* comes only from the feed, as in Registries/.nuget/nuget.config, so a package of the same name on nuget.org cannot
# stand in for it.
$consumerConfig = @'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="rac-local" value="/feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="rac-local"><package pattern="RaC.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
'@

# Uses a type of each assembly, so that each one must load, and prints the version that each one carries.
$consumerProgram = @'
using System.Reflection;
using Microsoft.CodeAnalysis.CSharp;
using RaC.Compiler;
using RaC.Graph;
using RaC.Sdk;

// A compilation without specifications gives an empty graph.
var compiler = new NativeCompiler();
if (compiler.Graph is not TraceGraph || compiler.Specs.Count != 0) throw new InvalidOperationException("Unexpected compilation.");
// Roslyn, which RaC.Compiler declares through RaC.Frontend.
var tree = CSharpSyntaxTree.ParseText("class C { }");
if (tree.GetDiagnostics().Any()) throw new InvalidOperationException("Roslyn reported diagnostics.");

foreach (var type in new[] { typeof(NativeCompiler), typeof(RaC.Frontend.StaticReader), typeof(Specification), typeof(TraceGraph), typeof(CSharpSyntaxTree) })
{
    var assembly = type.Assembly;
    var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
    Console.WriteLine($"{assembly.GetName().Name}={version.Split('+')[0]}");
}
'@

function Invoke-ConsumerStep {
    # Runs one command in the container and returns its output lines. Throws with the end of the output when it fails.
    param([string]$Engine, [string]$Container, [string]$Description, [string[]]$Command)
    $output = @(& $Engine exec -w /consumer $Container @Command 2>&1 | ForEach-Object { "$_" })
    if ($LASTEXITCODE -ne 0) { throw "$Description failed with exit code $LASTEXITCODE.`n$(($output | Select-Object -Last 30) -join "`n")" }
    return $output
}

function Test-LocalNuGetFeed {
    <#
    .SYNOPSIS
    Checks that a project outside the repository restores RaC.Compiler from the local NuGet feed and runs it.
    .DESCRIPTION
    A container sees only the feed, Registries/.nuget/feed, read-only: no Directory.* file and no source of the
    repository. It starts with an empty NuGet cache, creates a project that references RaC.Compiler alone, restores it,
    builds it for each framework and runs it. The program uses RaC.Compiler, RaC.Sdk, RaC.Graph and Roslyn, and
    prints the version of each. Returns one object per framework, and throws when a step fails or a version differs.
    .PARAMETER WorkspaceRoot
    Repository that holds Registries/.nuget/feed. The project is written in its .rac folder, and deleted afterwards.
    .PARAMETER Engine
    Container engine. auto takes RAC_ENGINE, then .container.yaml, then the first one that answers.
    .PARAMETER Image
    Image with a .NET SDK. Frameworks whose runtime the image lacks run on its newest runtime.
    .PARAMETER Version
    Version of the RaC packages. Defaults to the newest RaC.Compiler in the feed.
    .PARAMETER Framework
    Frameworks of the consumer. Defaults to those of RaC.Compiler.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [ValidateSet('auto', 'podman', 'docker')][string]$Engine = 'auto',
        [string]$Image = 'mcr.microsoft.com/dotnet/sdk:11.0',
        [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')][string]$Version,
        [ValidateSet('net10.0', 'net11.0')][string[]]$Framework = @('net10.0', 'net11.0')
    )
    $root = (Get-Item -LiteralPath $WorkspaceRoot -Force).FullName
    $feed = Join-Path $root 'Registries/.nuget/feed'
    if (-not $Version) {
        $newest = Get-ChildItem -LiteralPath $feed -Filter 'RaC.Compiler.*.nupkg' -File -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTimeUtc | Select-Object -Last 1
        if (-not $newest) { throw "No RaC.Compiler package in $feed. Run scripts/New-LocalNuGetFeed.ps1 first." }
        $Version = $newest.Name.Substring('RaC.Compiler.'.Length) -replace '\.nupkg$'
    }
    # RaC.Compiler names RaC.Sdk and RaC.Graph at its own version: New-LocalNuGetFeed packs them in the same run.
    foreach ($name in 'RaC.Compiler', 'RaC.Frontend', 'RaC.Sdk', 'RaC.Graph') {
        $package = Join-Path $feed "$name.$Version.nupkg"
        if (-not (Test-Path -LiteralPath $package -PathType Leaf)) { throw "Missing package $package. Run scripts/New-LocalNuGetFeed.ps1 first." }
    }
    $engineName = Resolve-ContainerEngine -Engine $Engine -WorkspaceRoot $root
    if (-not $PSCmdlet.ShouldProcess("RaC.Compiler $Version", "Restore, build and run a consumer in $Image with $engineName")) { return }

    $consumer = [IO.Path]::Combine($root, '.rac', 'nuget-consumer', [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $consumer -Force | Out-Null
    $container = $null
    try {
        [IO.File]::WriteAllText((Join-Path $consumer 'Consumer.csproj'), $consumerProject.Replace('{FRAMEWORKS}', $Framework -join ';').Replace('{VERSION}', $Version))
        [IO.File]::WriteAllText((Join-Path $consumer 'nuget.config'), $consumerConfig)
        [IO.File]::WriteAllText((Join-Path $consumer 'Program.cs'), $consumerProgram)

        # No shared NuGet cache: every package comes from its source in this run.
        $container = Invoke-ContainerEngine $engineName @(
            'run', '--detach', '--stop-timeout', '0', '--user', '0:0', '--security-opt', 'label=disable',
            '--env', 'DOTNET_ROLL_FORWARD=Major', '--env', 'DOTNET_NOLOGO=1', '--env', 'DOTNET_CLI_TELEMETRY_OPTOUT=1',
            '--mount', "type=bind,source=$feed,target=/feed,readonly",
            '--mount', "type=bind,source=$consumer,target=/consumer",
            '--entrypoint', 'sleep', $Image, 'infinity'
        ) | Select-Object -Last 1

        $null = Invoke-ConsumerStep $engineName $container 'Restore' @('dotnet', 'restore', '--configfile', 'nuget.config')
        $assets = Get-Content -LiteralPath (Join-Path $consumer 'obj/project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
        $libraries = @{}
        foreach ($key in $assets['libraries'].Keys) { $id, $resolved = $key -split '/', 2; $libraries[$id] = $resolved }
        foreach ($target in $Framework) {
            $null = Invoke-ConsumerStep $engineName $container "Build for $target" @('dotnet', 'build', '--no-restore', '-f', $target, '-c', 'Release')
            $lines = Invoke-ConsumerStep $engineName $container "Run on $target" @('dotnet', 'run', '--no-build', '-f', $target, '-c', 'Release')
            $loaded = @{}
            foreach ($line in $lines) { if ($line -match '^([A-Za-z.]+)=(.*)$') { $loaded[$Matches[1]] = $Matches[2] } }
            $problems = @(
                foreach ($name in 'RaC.Compiler', 'RaC.Frontend', 'RaC.Sdk', 'RaC.Graph') {
                    if ($libraries[$name] -ne $Version) { "restore took $name $($libraries[$name]), not $Version" }
                    if ($loaded[$name] -ne $Version) { "$name $($loaded[$name]) ran, not $Version" }
                }
                if (-not $loaded['Microsoft.CodeAnalysis.CSharp']) { 'Roslyn did not load' }
            )
            if ($problems) { throw "${target}: $($problems -join '; ')." }
            [pscustomobject]@{
                Framework = $target
                Version   = $Version
                Roslyn    = $libraries['Microsoft.CodeAnalysis.CSharp']
                Loaded    = ($loaded.GetEnumerator() | Sort-Object Key | ForEach-Object { "$($_.Key) $($_.Value)" }) -join ', '
            }
        }
    }
    finally {
        if ($container) { & $engineName rm -f $container | Out-Null }
        # The container wrote obj and bin as its root user; the host can still delete them.
        Remove-Item -LiteralPath $consumer -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Export-ModuleMember -Function 'Test-LocalNuGetFeed'
