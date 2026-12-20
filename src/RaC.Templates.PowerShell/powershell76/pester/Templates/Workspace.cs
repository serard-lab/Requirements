using RaC.Scaffold;
using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PowerShell.PowerShell76.Pester.Templates;

/// <summary>
/// build.ps1: the analyzer and the tests, which rac test runs as two checks, -Task Analyze then -Task Test. It imports
/// both modules at their exact versions, so that an older Pester of the computer is never used. PowerShell finds the
/// workspace's modules first, then those of the local registry. The analyzer reads files without loading modules, so it
/// reports a type that a class names and a module loads, such as a C# type of the product, as information, which is left
/// out. It writes the JUnit report where rac test reads it, and exits with 1 when a check fails: Pester's own exit code is
/// the number of failures, which Linux cuts to 8 bits, so 256 failures would pass.
/// </summary>
public class BuildScript : PowerShellTemplate
{
    public override IEnumerable<PlannedFile> Plan(PowerShellWorkspace workspace) => [File("build.ps1", Content(workspace))];

    protected virtual Code Content(PowerShellWorkspace workspace) => Code.Of($$"""
        #requires -Version {{VersionNumber(workspace.Version.PowerShell)}}
        <#
        .SYNOPSIS
        Analyzes and tests this workspace, as rac test does in its container.
        .DESCRIPTION
        Analyze runs PSScriptAnalyzer on the files of the workspace, with PSScriptAnalyzerSettings.psd1. Test runs the Pester
        tests of tests/, and writes their JUnit report in .rac/test-results/powershell, where rac test reads it. The script
        exits with 1 when the analyzer finds a problem, or when a test does not pass.
        .PARAMETER Task
        Analyze, Test or both, which is the default.
        #>
        [CmdletBinding()]
        param([ValidateSet('Analyze', 'Test')][string[]]$Task = @('Analyze', 'Test'))
        $ErrorActionPreference = 'Stop'

        # These exact versions, so that an older Pester of this computer is never used. Not with #requires: when that line
        # loads Pester, pwsh -File exits with 0 whatever this script returns.
        Import-Module Pester -RequiredVersion {{VersionNumber(workspace.Version.Pester)}}
        Import-Module PSScriptAnalyzer -RequiredVersion {{VersionNumber(workspace.Version.ScriptAnalyzer)}}

        # PowerShell looks for modules here first: those of this workspace, then those of the local registry, which rac copies
        # to .rac/registry before each run.
        $folders = @((Join-Path $PSScriptRoot 'modules'), (Join-Path $PSScriptRoot '.rac/registry'))
        $env:PSModulePath = ($folders + $env:PSModulePath) -join [IO.Path]::PathSeparator

        if ('Analyze' -in $Task) {
            $settings = Join-Path $PSScriptRoot 'PSScriptAnalyzerSettings.psd1'
            # Names that begin with a dot are left out: .rac holds reports and copies, which are not sources of this workspace.
            $sources = Get-ChildItem -LiteralPath $PSScriptRoot | Where-Object Name -NotLike '.*'
            # The analyzer loads no module, so a type that a class names and a module loads, such as a C# type of a product,
            # is unknown to it. It says so as information, which is left out.
            $findings = @(foreach ($source in $sources) {
                    Invoke-ScriptAnalyzer -Path $source.FullName -Recurse -Settings $settings | Where-Object Severity -NE 'Information'
                })
            $findings | Format-Table -AutoSize -Wrap | Out-Host
            if ($findings.Count) { exit 1 }
        }
        if ('Test' -in $Task) {
            $results = New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot '.rac/test-results/powershell')
            $configuration = New-PesterConfiguration
            $configuration.Run.Path = Join-Path $PSScriptRoot 'tests'
            $configuration.Run.PassThru = $true
            $configuration.Output.Verbosity = 'Detailed'
            $configuration.TestResult.Enabled = $true
            $configuration.TestResult.OutputFormat = 'JUnitXml'
            $configuration.TestResult.OutputPath = Join-Path $results.FullName 'junit.xml'
            # Pester's own exit code is the number of failures, which Linux cuts to 8 bits: 256 failures would pass.
            $run = Invoke-Pester -Configuration $configuration
            if (-not $run -or $run.Result -ne 'Passed') { exit 1 }
        }
        """);
}

/// <summary>
/// PSScriptAnalyzerSettings.psd1: errors and warnings, and the formatting rules, with braces on the same line. Two rules
/// are left out, each with its reason.
/// </summary>
public class AnalyzerSettings : PowerShellTemplate
{
    public override IEnumerable<PlannedFile> Plan(PowerShellWorkspace workspace) => [File("PSScriptAnalyzerSettings.psd1", Content(workspace))];

    protected virtual Code Content(PowerShellWorkspace workspace) => Code.Of($$"""
        # The settings of PSScriptAnalyzer, which build.ps1 -Task Analyze applies to every file of the workspace.
        @{
            Severity     = @('Error', 'Warning')
            ExcludeRules = @(
                # The catalogue holds text such as an em dash, and pwsh reads UTF-8 without a byte order mark.
                'PSUseBOMForUnicodeEncodedFile',
                # The rule does not follow a variable from Pester's BeforeAll to the It blocks that read it.
                'PSUseDeclaredVarsMoreThanAssignments'
            )
            # The formatting rules, which Invoke-Formatter applies too.
            Rules        = @{
                PSPlaceOpenBrace           = @{ Enable = $true; OnSameLine = $true; NewLineAfter = $true; IgnoreOneLineBlock = $true }
                PSPlaceCloseBrace          = @{ Enable = $true; NewLineAfter = $false; IgnoreOneLineBlock = $true; NoEmptyLineBefore = $false }
                PSUseConsistentIndentation = @{ Enable = $true; Kind = 'space'; IndentationSize = 4; PipelineIndentation = 'IncreaseIndentationForFirstPipeline' }
                PSUseConsistentWhitespace  = @{
                    Enable                                  = $true
                    CheckInnerBrace                         = $true
                    CheckOpenBrace                          = $true
                    CheckOpenParen                          = $true
                    CheckOperator                           = $true
                    CheckPipe                               = $true
                    CheckPipeForRedundantWhitespace         = $true
                    CheckSeparator                          = $true
                    CheckParameter                          = $true
                    # The = of a hashtable on several lines is aligned instead, as the next rule asks.
                    IgnoreAssignmentOperatorInsideHashTable = $true
                }
                PSAlignAssignmentStatement = @{ Enable = $true; CheckHashtable = $true }
            }
        }
        """);
}

/// <summary>
/// One Containerfile per PowerShell line: the .NET SDK image, which holds PowerShell, pinned by digest, then Pester and
/// PSScriptAnalyzer at the exact versions that build.ps1 imports, for every user. sh would expand $ErrorActionPreference
/// in double quotes, so the command is in single quotes; with Stop, a failed install fails the build.
/// </summary>
public class ToolchainImage : PowerShellTemplate
{
    public override IEnumerable<PlannedFile> Plan(PowerShellWorkspace workspace) =>
        workspace.Runtimes.Select(runtime => File(workspace.Containerfile(runtime), Content(workspace, runtime)));

    protected virtual Code Content(PowerShellWorkspace workspace, Runtime runtime) => Code.Of($$"""
        # The image that rac test runs this workspace in. rac.toolchain.json names this file. The .NET SDK holds PowerShell {{VersionNumber(runtime.Version)}}.
        FROM {{runtime.Image.Reference}}
        # The modules that build.ps1 imports, at the same versions, for every user. With Stop, a failed install fails the build.
        RUN pwsh -NoProfile -NonInteractive -Command '$ErrorActionPreference = "Stop"; \
            Install-PSResource -Name Pester -Version "[{{VersionNumber(workspace.Version.Pester)}}]" -Repository PSGallery -Scope AllUsers -TrustRepository; \
            Install-PSResource -Name PSScriptAnalyzer -Version "[{{VersionNumber(workspace.Version.ScriptAnalyzer)}}]" -Repository PSGallery -Scope AllUsers -TrustRepository'
        """);
}
