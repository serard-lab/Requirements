#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Read-TestResult, which reads the TRX report of dotnet test.
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'Test-GoldenWorkspace.psm1')) -ErrorAction Stop

function Invoke-RacDesign {
    <#
    .SYNOPSIS
    Runs one rac design command with --json, and returns what it printed with its exit code.
    .DESCRIPTION
    The exit code of rac design is part of its answer: 0 clean, 1 pending changes, 2 invalid inputs, 3 conflicts. Throws
    when the code is not one of -Expect, with everything that the command wrote.
    .PARAMETER Rac
    The rac.dll to run.
    .PARAMETER Arguments
    The arguments after rac design, without --json.
    .PARAMETER Expect
    The exit codes that the caller is ready for.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Rac,
        [Parameter(Mandatory)][string[]]$Arguments,
        [int[]]$Expect = @(0)
    )
    $errors = [Collections.Generic.List[string]]::new()
    $lines = @(& dotnet $Rac design @Arguments --json 2>&1 | ForEach-Object { if ($_ -is [Management.Automation.ErrorRecord]) { $errors.Add("$_") } else { "$_" } })
    $code = $LASTEXITCODE
    if ($code -notin $Expect) { throw "rac design $($Arguments -join ' ') exited with $code, not with $($Expect -join ' or '):`n$($lines -join "`n")`n$($errors -join "`n")" }
    [pscustomobject]@{ ExitCode = $code; Answer = ($lines -join "`n" | ConvertFrom-Json) }
}

function Get-PublicType {
    <#
    .SYNOPSIS
    Returns the full names of the public types of an assembly, read from its metadata. No code of the assembly is loaded.
    #>
    [CmdletBinding()]
    [OutputType([string[]])]
    param([Parameter(Mandatory)][string]$Path)
    $stream = [IO.File]::OpenRead($Path)
    try {
        $image = [Reflection.PortableExecutable.PEReader]::new($stream)
        try {
            $reader = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($image)
            $names = foreach ($handle in $reader.TypeDefinitions) {
                $type = $reader.GetTypeDefinition($handle)
                if (($type.Attributes -band [Reflection.TypeAttributes]::VisibilityMask) -eq [Reflection.TypeAttributes]::Public) {
                    "$($reader.GetString($type.Namespace)).$($reader.GetString($type.Name))"
                }
            }
            , [string[]]@($names | Sort-Object)
        }
        finally { $image.Dispose() }
    }
    finally { $stream.Dispose() }
}

function Get-SourceDigest {
    <#
    .SYNOPSIS
    Returns the SHA-256 of every file under a folder, by relative path, leaving out what a build or a test run writes.
    #>
    [CmdletBinding()]
    [OutputType([hashtable])]
    param([Parameter(Mandatory)][string]$Path)
    $digests = @{}
    foreach ($file in Get-ChildItem -LiteralPath $Path -Recurse -File -Force) {
        $relative = [IO.Path]::GetRelativePath($Path, $file.FullName) -replace '\\', '/'
        if ($relative -match '(^|/)(bin|obj|\.rac|target|vendor|node_modules|\.venv)/') { continue }
        $digests[$relative] = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
    }
    $digests
}

function Get-RacCli {
    <#
    .SYNOPSIS
    Builds the rac of this repository's sources, and returns the path of its rac.dll.
    .PARAMETER NoBuild
    Return the path of the rac.dll that an earlier build wrote.
    #>
    [CmdletBinding()]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release',
        [switch]$NoBuild
    )
    $cli = [IO.Path]::Combine($WorkspaceRoot, 'src', 'RaC.Cli')
    if (-not $NoBuild) {
        $log = @(& dotnet build $cli -c $Configuration -f $Framework --nologo -v quiet 2>&1 | ForEach-Object { "$_" })
        if ($LASTEXITCODE -ne 0) { throw "dotnet build $cli failed:`n$($log -join "`n")" }
    }
    [IO.Path]::Combine($cli, 'bin', $Configuration, $Framework, 'rac.dll')
}

function Build-GeneratedWorkspace {
    <#
    .SYNOPSIS
    Packs the shared packages that a plan uses into the registry of its workspace, and builds the workspace of the plan.
    .DESCRIPTION
    The workspaces are those of one rac design generate: the plan last, after the packages that it imports. Each package
    is packed into .rac/registry of the plan's workspace, where its nuget.config reads it. The caller sets NUGET_PACKAGES
    when the packages that NuGet restores must not stay in the cache of the user. Returns the folder and the solution of
    the plan, the packages, whether the build passed and its log. Throws when a package cannot be packed.
    .PARAMETER Root
    The folder that holds the workspaces.
    .PARAMETER Workspaces
    The workspaces as rac design generate --json lists them: product and directory.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Root,
        [Parameter(Mandatory)][object[]]$Workspaces
    )
    $last = $Workspaces[-1]
    $folder = [IO.Path]::Combine($Root, $last.directory)
    $registry = [IO.Path]::Combine($folder, '.rac', 'registry')
    foreach ($workspace in $Workspaces | Select-Object -SkipLast 1) {
        $project = [IO.Path]::Combine($Root, $workspace.directory, "$($workspace.product).CSharp")
        $log = @(& dotnet pack $project -c Release -o $registry --nologo -v quiet 2>&1 | ForEach-Object { "$_" })
        if ($LASTEXITCODE -ne 0) { throw "dotnet pack $project failed:`n$($log -join "`n")" }
    }
    $solution = [IO.Path]::Combine($folder, "$($last.product).slnx")
    $log = @(& dotnet build $solution -c Release --nologo -v quiet 2>&1 | ForEach-Object { "$_" })
    $built = $LASTEXITCODE -eq 0
    [pscustomobject]@{
        Folder   = $folder
        Solution = $solution
        Packages = @(if (Test-Path -LiteralPath $registry) { Get-ChildItem -LiteralPath $registry -Filter '*.nupkg' | ForEach-Object Name })
        Built    = $built
        Log      = $log
    }
}

function Test-GeneratedProduct {
    <#
    .SYNOPSIS
    Lints the shared packages of one rac design generate, and tests the plan's workspace in its container.
    .DESCRIPTION
    Each package workspace must pass the linters of its language. The plan's workspace runs as a golden workspace does
    (Test-GoldenWorkspace): in a copy with registries of its own, which first receive each package with rac publish; it
    must install, compile and pass its linters, and each of its tests must fail with its qualified ID and its reason.
    Returns the tests and the problems.
    .PARAMETER Rac
    The rac executable.
    .PARAMETER Root
    The folder that holds the workspaces.
    .PARAMETER Workspaces
    The workspaces as rac design generate --json lists them: the plan last, after the packages that it imports.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Rac,
        [Parameter(Mandatory)][string]$Root,
        [Parameter(Mandatory)][object[]]$Workspaces
    )
    $problems = [Collections.Generic.List[string]]::new()
    $packages = @($Workspaces | Select-Object -SkipLast 1 | ForEach-Object { [IO.Path]::Combine($Root, $_.directory) })
    foreach ($package in $packages) {
        foreach ($lint in Invoke-WorkspaceLinter -Rac $Rac -Workspace $package) {
            if (-not $lint.Passed) { $problems.Add("$($lint.Linter) does not accept $(Split-Path $package -Leaf):`n$(($lint.Output | Select-Object -Last 30) -join "`n")") }
        }
    }
    $tests = @()
    try {
        $tested = @(Test-GoldenWorkspace -WorkspaceRoot $WorkspaceRoot -Path ([IO.Path]::Combine($Root, $Workspaces[-1].directory)) -Uses $packages -Rac $Rac)
        $tests = @($tested | ForEach-Object Tests)
    }
    catch { $problems.Add("$_") }
    [pscustomobject]@{
        Packages = @($Workspaces | Select-Object -SkipLast 1 | ForEach-Object directory)
        Built    = -not $problems.Count
        Types    = @()
        Tests    = $tests
        Problems = @($problems)
    }
}

function Test-GeneratedCSharp {
    <#
    .SYNOPSIS
    Builds the C# of one rac design generate, and runs the pending checks of the plan.
    .DESCRIPTION
    The packages go to the registry of the plan's workspace (Build-GeneratedWorkspace). Each test must fail with its
    qualified ID and its reason. Returns the packages, whether the build passed, the public types of the plan's assembly,
    the names of the tests and the problems. The caller sets NUGET_PACKAGES when the restored packages must not stay in
    the user's cache.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Root,
        [Parameter(Mandatory)][object[]]$Workspaces
    )
    $problems = [Collections.Generic.List[string]]::new()
    $dash = [char]0x2014
    $build = Build-GeneratedWorkspace -Root $Root -Workspaces $Workspaces
    $types = @()
    $tests = @()
    if (-not $build.Built) { $problems.Add("dotnet build $($build.Solution) failed:`n$($build.Log -join "`n")") }
    else {
        $product = $Workspaces[-1].product
        $assembly = Get-ChildItem -LiteralPath ([IO.Path]::Combine($build.Folder, "$product.CSharp", 'bin', 'Release')) -Recurse -Filter "$product.CSharp.dll" | Select-Object -First 1
        $types = Get-PublicType -Path $assembly.FullName
        $log = @(& dotnet test $build.Solution -c Release --no-build --nologo 2>&1 | ForEach-Object { "$_" })
        $testExit = $LASTEXITCODE
        $results = [IO.Path]::Combine($build.Folder, '.rac', 'test-results')
        $tests = @(if (Test-Path -LiteralPath $results) { Read-TestResult -Path $results })
        if (-not $tests.Count) { $problems.Add("No test result was written:`n$($log -join "`n")") }
        elseif ($testExit -eq 0) { $problems.Add('dotnet test succeeded. A pending check must fail until someone writes it.') }
        foreach ($test in $tests) {
            if (-not $test.Failed) { $problems.Add("$($test.Name) passed. A pending check must fail.") }
            # MSTest puts its own words before the message of Assert.Fail.
            elseif (-not "$($test.Message)".Contains("$($test.Name) $dash ")) { $problems.Add("$($test.Name) failed with '$($test.Message)', not with its reason.") }
        }
    }
    [pscustomobject]@{ Packages = $build.Packages; Built = $build.Built; Types = $types; Tests = @($tests | ForEach-Object Name); Problems = @($problems) }
}

function Test-DesignGeneration {
    <#
    .SYNOPSIS
    Generates the product of a plan in one language from the designs of a system that has no code, builds it, and checks
    how it behaves.
    .DESCRIPTION
    Works on a copy of the workspace of the manifest, under .rac/design-generation, with the rac of this repository's
    sources:
    1. rac design derive, then apply with its token: the designs are accepted.
    2. rac design generate for the plan, then apply with its token: one workspace for the plan, and one for each shared
       package that it imports. The copy holds no C# before that.
    3. C#, with the .NET SDK of this computer: each package is packed into .rac/registry of the plan's workspace, where
       its nuget.config reads it. The packages that NuGet restores go to a folder of the run, so that nothing of it stays
       in the cache of the user. Another language, or C# with -Container, in its container: each package passes the
       linters of the language, and goes to registries of the run with rac publish (Test-GeneratedProduct).
    4. The plan's workspace is built, and its tests run: each pending check must fail with its qualified ID and its
       reason. Another language also installs the packages and passes its linters, as a golden workspace does.
    5. rac design generate again: it must be clean, and applying it must change no file.
    Returns one object with the workspaces, the packages, the public types of the plan's assembly (C# only), the tests
    and the problems. Throws when there is a problem, unless -PassThru is given.
    .PARAMETER Target
    The language: csharp, or php, powershell, python, rust or typescript, which need a container engine.
    .PARAMETER Manifest
    The manifest of the workspace. Defaults to the Saga fixture, tests/RaC.Modeling.Tests/Fixtures/Saga/models/plans.yaml.
    .PARAMETER Plan
    The plan to generate, by its ID or its name.
    .PARAMETER Container
    C# only: publish the packages with rac publish and run the tests with rac test, in the container of the toolchain,
    as the other languages do, instead of with the .NET SDK of this computer.
    .PARAMETER Keep
    Leave the copy in place, to look at what was generated. The object names its folder.
    .PARAMETER PassThru
    Return the object even when there is a problem, instead of throwing.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Manifest,
        [string]$Plan = 'Orders',
        [string]$Target = 'csharp',
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release',
        [switch]$NoBuild,
        [switch]$Container,
        [switch]$Keep,
        [switch]$PassThru
    )
    if ($Container -and $Target -ne 'csharp') { throw "-Container is for C#: $Target always runs in its container." }
    if (-not $Manifest) { $Manifest = [IO.Path]::Combine($WorkspaceRoot, 'tests', 'RaC.Modeling.Tests', 'Fixtures', 'Saga', 'models', 'plans.yaml') }
    $manifestPath = (Resolve-Path -LiteralPath $Manifest).ProviderPath
    $models = Split-Path $manifestPath -Parent
    $source = Split-Path $models -Parent

    $rac = Get-RacCli -WorkspaceRoot $WorkspaceRoot -Framework $Framework -Configuration $Configuration -NoBuild:$NoBuild

    $run = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'design-generation', [guid]::NewGuid().ToString('N'))
    $copy = [IO.Path]::Combine($run, 'workspace')
    $problems = [Collections.Generic.List[string]]::new()
    $packagesBefore = $env:NUGET_PACKAGES
    try {
        New-Item -ItemType Directory -Path $copy -Force | Out-Null
        # Only the models: a system exists before its programs, and the run must not find any.
        Copy-Item -LiteralPath $models -Destination ([IO.Path]::Combine($copy, (Split-Path $models -Leaf))) -Recurse
        $existing = @(Get-ChildItem -LiteralPath $copy -Recurse -File -Include '*.cs', '*.csproj')
        if ($existing.Count) { throw "The folder of the manifest holds C# already: $($existing[0].FullName). The run must start from models alone." }
        $manifestCopy = [IO.Path]::Combine($copy, (Split-Path $models -Leaf), (Split-Path $manifestPath -Leaf))

        # 1. Accept the designs.
        $derived = Invoke-RacDesign -Rac $rac -Arguments 'derive', $manifestCopy -Expect 1
        $null = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifestCopy, '--proposal', $derived.Answer.token

        # 2. Generate the plan and what it imports.
        $selection = 'generate', $manifestCopy, '--plan', $Plan, '--target', $Target
        $preview = Invoke-RacDesign -Rac $rac -Arguments $selection -Expect 1
        $applied = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifestCopy, '--proposal', $preview.Answer.token
        $workspaces = @($preview.Answer.workspaces)
        $generated = @{}
        foreach ($workspace in $workspaces) { $generated[$workspace.directory] = Get-SourceDigest -Path ([IO.Path]::Combine($copy, $workspace.directory)) }

        # 3. The packages that the plan uses go to a registry of the run. 4. The plan is built, and its pending checks run.
        $product = if ($Target -eq 'csharp' -and -not $Container) {
            # NuGet restores to a folder of the run, so that nothing of it stays in the cache of the user.
            $env:NUGET_PACKAGES = [IO.Path]::Combine($run, 'nuget-packages')
            Test-GeneratedCSharp -Root $copy -Workspaces $workspaces
        }
        else {
            $windows = [Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT
            Test-GeneratedProduct -WorkspaceRoot $WorkspaceRoot -Rac ([IO.Path]::ChangeExtension($rac, $(if ($windows) { '.exe' } else { $null }))) -Root $copy -Workspaces $workspaces
        }
        foreach ($problem in $product.Problems) { $problems.Add($problem) }

        # 5. A second generation finds nothing to do, and changes nothing.
        $second = Invoke-RacDesign -Rac $rac -Arguments $selection -Expect 0, 1, 3
        if ($second.Answer.status -ne 'clean') { $problems.Add("The second rac design generate says '$($second.Answer.status)', not 'clean'.") }
        $again = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifestCopy, '--proposal', $second.Answer.token -Expect 0, 3
        $rewritten = @(foreach ($workspace in $workspaces) {
                $now = Get-SourceDigest -Path ([IO.Path]::Combine($copy, $workspace.directory))
                foreach ($path in @($generated[$workspace.directory].Keys) + @($now.Keys) | Sort-Object -Unique) {
                    if ($generated[$workspace.directory][$path] -ne $now[$path]) { "$($workspace.directory)/$path" }
                }
            })
        if ($rewritten.Count) { $problems.Add("The second run changed $($rewritten -join ', ').") }
        if (@($again.Answer.written).Count) { $problems.Add("The second apply says that it wrote $(@($again.Answer.written).Count) files.") }

        $result = [pscustomobject]@{
            Manifest   = $manifestPath
            Plan       = $Plan
            Target     = $Target
            Folder     = if ($Keep) { $copy } else { $null }
            Workspaces = @($workspaces | ForEach-Object { "$($_.product) ($($_.unit)): $($_.directory), $(@($_.files).Count) files" })
            Written    = @($applied.Answer.written).Count
            Packages   = $product.Packages
            Built      = $product.Built
            Container  = $Target -ne 'csharp' -or [bool]$Container
            Types      = $product.Types
            Tests      = $product.Tests
            SecondRun  = $second.Answer.status
            Rewritten  = $rewritten
            Problems   = @($problems)
        }
    }
    finally {
        $env:NUGET_PACKAGES = $packagesBefore
        if (-not $Keep) { Remove-Item -LiteralPath $run -Recurse -Force -ErrorAction SilentlyContinue }
    }
    if ($problems.Count -and -not $PassThru) { throw "The generation of $Plan in $Target does not behave as a new product must:`n$($problems -join "`n")" }
    $result
}

Export-ModuleMember -Function 'Invoke-RacDesign', 'Get-PublicType', 'Get-SourceDigest', 'Get-RacCli', 'Build-GeneratedWorkspace', 'Test-GeneratedCSharp', 'Test-GeneratedProduct', 'Test-DesignGeneration'
