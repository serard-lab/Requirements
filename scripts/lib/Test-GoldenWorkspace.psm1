#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The fixtures whose product uses the product of another one, as StandardFixtures declares them.
$script:dependencies = @{ builder = 'result' }

# The PHP linters, which Composer installs in a folder of their own in the container. rac run has installed the
# workspace's packages, which PHPStan reads.
$script:phpTools = 'COMPOSER_HOME=/tmp/rac-php-tools composer global require --no-interaction --no-progress --quiet phpstan/phpstan:2.4.0 friendsofphp/php-cs-fixer:v3.95.33'

# What a new scaffold must pass besides its compiler, by target.
$script:linters = @{
    rust = @(('cargo', 'fmt', '--all', '--check'), ('cargo', 'clippy', '--workspace', '--all-targets', '--', '--deny', 'warnings'))
    # The workspace does not depend on Prettier, so npx fetches this version. tsc checks the rest.
    typescript = @(, @('npx', '--yes', 'prettier@3.10.3', '--check', '**/*.ts'))
    # Python checks no types itself, so mypy does, with the workspace's packages installed. Files mounted from Windows look
    # executable, which a checkout on Linux does not, so Ruff's rule about it is left out.
    python = @(('uvx', 'ruff@0.17.7', 'format', '--check'), ('uvx', 'ruff@0.17.7', 'check', '--ignore', 'EXE002'),
        ('uv', 'run', '--with', 'mypy==2.5.0', 'mypy', '--strict', 'packages', 'tests'))
    # PHP checks no types itself, so PHPStan does, with the workspace's phpstan.dist.neon. The workspace does not depend on
    # either tool, so Composer installs them outside it. Its .php-cs-fixer.dist.php allows PHP lines newer than PHP-CS-Fixer.
    php = @(
        ('sh', '-c', "$script:phpTools && /tmp/rac-php-tools/vendor/bin/phpstan analyse --no-progress --memory-limit=1G"),
        ('sh', '-c', "$script:phpTools && /tmp/rac-php-tools/vendor/bin/php-cs-fixer check --diff --using-cache=no"))
    # build.ps1 -Task Analyze runs PSScriptAnalyzer, which reads PowerShell only. The C# types of a module compile without
    # warnings when it is imported; dotnet format, which the image's .NET SDK holds, checks their layout without a project.
    # A workspace without a product has no modules folder.
    powershell = @(, @('sh', '-c', 'test ! -d modules || dotnet format whitespace modules --folder --verify-no-changes'))
}

function Get-WorkspaceLinter {
    <#
    .SYNOPSIS
    Returns the linters that a workspace of a target must pass besides its compiler, each one as a command and its arguments.
    .PARAMETER Target
    The target of the workspace's rac.toolchain.json, such as python. A target without linters returns nothing.
    #>
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Target)
    foreach ($linter in $script:linters[$Target]) { if ($linter) { , [string[]]$linter } }
}

function Invoke-WorkspaceLinter {
    <#
    .SYNOPSIS
    Runs each linter of a workspace's target in its container with rac run, and returns one object per linter: its
    command, whether it accepted the workspace, and what it wrote.
    .PARAMETER Rac
    The rac executable.
    .PARAMETER Workspace
    The workspace, with its rac.toolchain.json.
    .PARAMETER Version
    The version of the toolchain, such as 8.5. Optional: the default one of rac.toolchain.json.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Rac,
        [Parameter(Mandatory)][string]$Workspace,
        [string]$Version
    )
    $toolchain = Get-Content -LiteralPath ([IO.Path]::Combine($Workspace, 'rac.toolchain.json')) -Raw | ConvertFrom-Json
    foreach ($linter in Get-WorkspaceLinter -Target $toolchain.target) {
        $arguments = @('run', '--workspace', $Workspace) + @(if ($Version) { '--version', $Version }) + '--' + $linter
        $lint = @(& $Rac @arguments 2>&1 | ForEach-Object { "$_" })
        [pscustomobject]@{ Linter = $linter[0..1] -join ' '; Passed = $LASTEXITCODE -eq 0; Output = $lint }
    }
}

function Find-GoldenWorkspace {
    <#
    .SYNOPSIS
    Returns the golden workspaces whose name, target/version/profile/fixture, matches a wildcard pattern.
    .DESCRIPTION
    Each template pack project, src/RaC.Templates.<Target>, holds them in <version>/<profile>/Golden/<fixture>.
    #>
    [CmdletBinding()]
    [OutputType([string[]])]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Name = '*'
    )
    $source = [IO.Path]::Combine($WorkspaceRoot, 'src')
    foreach ($pack in Get-ChildItem -LiteralPath $source -Directory -Filter 'RaC.Templates.*') {
        $target = $pack.Name.Substring('RaC.Templates.'.Length).ToLowerInvariant()
        foreach ($version in Get-ChildItem -LiteralPath $pack.FullName -Directory) {
            foreach ($profileFolder in Get-ChildItem -LiteralPath $version.FullName -Directory) {
                $golden = [IO.Path]::Combine($profileFolder.FullName, 'Golden')
                if (-not (Test-Path -LiteralPath $golden -PathType Container)) { continue }
                foreach ($fixture in Get-ChildItem -LiteralPath $golden -Directory) {
                    if ("$target/$($version.Name)/$($profileFolder.Name)/$($fixture.Name)" -like $Name) { $fixture.FullName }
                }
            }
        }
    }
}

function Read-TestResult {
    <#
    .SYNOPSIS
    Returns one object per test of the reports under a folder: its name, whether it failed, and the message.
    .DESCRIPTION
    Reads JUnit files (*.xml), which Vitest, PHPUnit, Pester and cargo-nextest write, and TRX files (*.trx), which dotnet
    test writes. In a TRX file, the name of a test is its display name. In a JUnit file, a rac_id property, which
    pytest writes, names the test. A runner that names tests by class and method, as PHPUnit does, has a test index: a
    JSON object from class::method to the qualified ID. Its names replace those. Otherwise the name of a JUnit test case
    loses the classname and the dot that a runner puts before it, as Pester writes RESULT.RESULT:AC-MAP-001 for the
    test RESULT:AC-MAP-001 in the block RESULT.
    .PARAMETER Index
    The test index, such as rac.test-index.g.json. Optional.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Path,
        [string]$Index
    )
    $ids = @{}
    if ($Index -and (Test-Path -LiteralPath $Index -PathType Leaf)) {
        foreach ($entry in (Get-Content -LiteralPath $Index -Raw | ConvertFrom-Json).PSObject.Properties) { $ids[$entry.Name] = $entry.Value }
    }
    foreach ($file in Get-ChildItem -LiteralPath $Path -Recurse -File | Where-Object Extension -in '.xml', '.trx') {
        $xml = New-Object Xml.XmlDocument
        $xml.Load($file.FullName)
        if ($file.Extension -eq '.trx') {
            $ns = New-Object Xml.XmlNamespaceManager $xml.NameTable
            $ns.AddNamespace('t', 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010')
            foreach ($result in $xml.SelectNodes('//t:UnitTestResult', $ns)) {
                $message = $result.SelectSingleNode('t:Output/t:ErrorInfo/t:Message', $ns)
                [pscustomobject]@{
                    Name    = $result.GetAttribute('testName')
                    Failed  = $result.GetAttribute('outcome') -ne 'Passed'
                    Message = if ($message) { $message.InnerText } else { $null }
                }
            }
            continue
        }
        foreach ($case in $xml.SelectNodes('//testcase')) {
            $problem = $case.SelectSingleNode('failure|error')
            $name = $case.GetAttribute('name')
            # PHPUnit writes the PHP class in class, cargo-nextest the binary in classname.
            $class = if ($case.GetAttribute('class')) { $case.GetAttribute('class') } else { $case.GetAttribute('classname') }
            $runnerName = "$class::$name"
            $property = $case.SelectSingleNode("properties/property[@name='rac_id']")
            $classname = $case.GetAttribute('classname')
            [pscustomobject]@{
                Name    = if ($property) { $property.GetAttribute('value') } elseif ($ids.ContainsKey($runnerName)) { $ids[$runnerName] }
                elseif ($classname -and $name.StartsWith("$classname.", [StringComparison]::Ordinal)) { $name.Substring($classname.Length + 1) } else { $name }
                Failed  = $null -ne $problem
                # PHPUnit writes the reason as the text of the element, with no message attribute. cargo-nextest writes a
                # short message, and the panic in the text or in system-err.
                Message = if (-not $problem) { $null } else { (@($problem.GetAttribute('message'), $problem.InnerText) + @($case.SelectNodes('system-out|system-err') | ForEach-Object InnerText)) -join "`n" }
            }
        }
    }
}

function Test-GoldenWorkspace {
    <#
    .SYNOPSIS
    Runs rac test on a copy of each golden workspace, and checks that every acceptance test fails as generated.
    .DESCRIPTION
    A new scaffold must install, compile without errors and run: every step of rac test but the last, the tests, must
    succeed. Each of its tests must fail with its qualified ID and the reason from the catalogue. The linters of its
    language must accept it. Each version of the workspace's rac.toolchain.json runs, one after the other. The copy goes to .rac/golden, so the golden files stay as they are. A golden workspace
    gets registries of its own, which first receive the product that it uses. Returns one object per workspace, and
    throws when one of them does not behave like that.
    .PARAMETER Path
    Workspaces to test instead of the golden ones, such as those that rac scaffold has just written. They are copied too,
    and take the products that they use from the registries of the repository, unless -Uses is given.
    .PARAMETER Uses
    With -Path: workspaces whose products the tested ones use, in the order to publish them. Each run then gets registries
    of its own, which receive a copy of each, as a golden workspace gets the product of the fixture that it uses.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Name = '*',
        [string[]]$Path,
        [string[]]$Uses,
        [string]$Rac
    )
    if (-not $Rac) {
        $windows = [Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT
        $Rac = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'bin', $(if ($windows) { 'rac.exe' } else { 'rac' }))
    }
    if (-not (Test-Path -LiteralPath $Rac -PathType Leaf)) { throw "rac not found at $Rac. Run scripts/Initialize-Rac.ps1 first." }
    $workspaces = @(if ($Path) { $Path | ForEach-Object { (Resolve-Path -LiteralPath $_).ProviderPath } }
        else { Find-GoldenWorkspace -WorkspaceRoot $WorkspaceRoot -Name $Name })
    if (-not $workspaces.Count) { throw "No golden workspace matches '$Name'." }
    if ($Uses -and -not $Path) { throw '-Uses goes with -Path: a golden workspace uses the product of the fixture that StandardFixtures names.' }
    $products = @($Uses | Where-Object { $_ } | ForEach-Object { (Resolve-Path -LiteralPath $_).ProviderPath })
    $dash = [char]0x2014
    $failures = @()
    foreach ($workspace in $workspaces) {
        $label = $(if ($workspace.StartsWith($WorkspaceRoot)) { $workspace.Substring($WorkspaceRoot.Length).TrimStart('\', '/') } else { $workspace }) -replace '\\', '/'
        # Inside the repository, so that its .container.yaml applies.
        $root = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'golden', [guid]::NewGuid().ToString('N'))
        $copy = [IO.Path]::Combine($root, 'workspace')
        try {
            New-Item -ItemType Directory -Path $root -Force | Out-Null
            Copy-Item -LiteralPath $workspace -Destination $copy -Recurse
            if (-not $Path -or $products.Count) {
                # rac uses the nearest Registries folder, so what is published here does not reach the user's.
                New-Item -ItemType Directory -Path ([IO.Path]::Combine($root, 'Registries')) | Out-Null
                $used = @(if ($Path) { $products } else {
                        $fixture = $script:dependencies[(Split-Path $workspace -Leaf)]
                        if ($fixture) { [IO.Path]::Combine((Split-Path $workspace -Parent), $fixture) } })
                foreach ($source in $used) {
                    $product = [IO.Path]::Combine($root, 'uses', (Split-Path $source -Leaf))
                    New-Item -ItemType Directory -Path (Split-Path $product -Parent) -Force | Out-Null
                    Copy-Item -LiteralPath $source -Destination $product -Recurse
                    $published = @(& $Rac publish --workspace $product 2>&1 | ForEach-Object { "$_" })
                    if ($LASTEXITCODE -ne 0) { throw "$label uses the product of $source, which could not be published:`n$($published -join "`n")" }
                }
            }
            # Each version runs alone, so that its report is read before the next one replaces it.
            $toolchain = Get-Content -LiteralPath ([IO.Path]::Combine($copy, 'rac.toolchain.json')) -Raw | ConvertFrom-Json
            $versions = @(if ($toolchain.PSObject.Properties['versions']) { $toolchain.versions.PSObject.Properties.Name } else { $null })
            $index = [IO.Path]::Combine($copy, 'rac.test-index.g.json')
            $results = [IO.Path]::Combine($copy, '.rac', 'test-results')
            $output = @()
            $exitCodes = @()
            $tests = @()
            $problems = @()
            foreach ($version in $versions) {
                $at = if ($versions.Count -gt 1) { "$version`: " } else { '' }
                Remove-Item -LiteralPath $results -Recurse -Force -ErrorAction SilentlyContinue
                $arguments = @('test', '--workspace', $copy) + @(if ($version) { '--version', $version })
                $run = @(& $Rac @arguments 2>&1 | ForEach-Object { "$_" })
                $exitCode = $LASTEXITCODE
                $output += $run
                $exitCodes += $exitCode
                $ran = @(if (Test-Path -LiteralPath $results) { Read-TestResult -Path $results -Index $index })
                $tests += $ran
                if ($exitCode -ne 1) { $problems += "${at}rac test exited with $exitCode instead of 1, the code for failed tests." }
                if (-not $ran.Count) { $problems += "${at}No test result was written." }
                # rac test also returns 1 when a step before the tests fails, such as a compiler or a linter. The runner names
                # each failed step, and only the last one, the tests, may fail: another step follows any other.
                for ($line = 0; $line -lt $run.Count; $line++) {
                    if ($run[$line] -notmatch '^Failed with exit code -?[0-9]+: (.*)$') { continue }
                    $step = $Matches[1]
                    if (@($run | Select-Object -Skip ($line + 1) | Where-Object { $_.StartsWith('> ') }).Count) { $problems += "${at}A step before the tests failed: $step" }
                }
                # A language that compiles while it tests fails in its last step, so the compiler's own messages are read too.
                foreach ($line in $run -match '\berror (TS|CS)[0-9]+|PHP (Parse|Fatal) error|\berror\[E[0-9]+\]') { $problems += "${at}The compiler failed: $line" }
                foreach ($test in $ran) {
                    if (-not $test.Failed) { $problems += "${at}$($test.Name) passed. A new scaffold's test must fail." }
                    # A runner can put its own words first, as MSTest's Assert.Fail does.
                    elseif (-not "$($test.Message)".Contains("$($test.Name) $dash ")) { $problems += "${at}$($test.Name) failed with '$($test.Message)', not with its reason." }
                }
                foreach ($group in $ran | Group-Object Name | Where-Object Count -gt 1) { $problems += "${at}$($group.Name) ran $($group.Count) times." }
                foreach ($lint in Invoke-WorkspaceLinter -Rac $Rac -Workspace $copy -Version $version) {
                    if (-not $lint.Passed) {
                        $problems += "${at}$($lint.Linter) does not accept the workspace."
                        $output += $lint.Output
                    }
                }
            }
            $result = [pscustomobject]@{
                Workspace = $label
                Versions  = @($versions)
                ExitCode  = @($exitCodes)
                Tests     = @($tests | ForEach-Object Name)
                Problems  = $problems
            }
            if ($problems.Count) {
                $failures += "${label}:`n  $($problems -join "`n  ")`n  Output of rac test:`n    $(($output | Select-Object -Last 40) -join "`n    ")"
            }
            $result
        }
        finally {
            Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
    if ($failures.Count) { throw "Golden workspaces that do not behave as generated:`n$($failures -join "`n")" }
    # rac test exits with 1 when the tests fail, as they must here. That code is not the outcome of this check.
    $global:LASTEXITCODE = 0
}

Export-ModuleMember -Function 'Get-WorkspaceLinter', 'Invoke-WorkspaceLinter', 'Find-GoldenWorkspace', 'Read-TestResult', 'Test-GoldenWorkspace'
