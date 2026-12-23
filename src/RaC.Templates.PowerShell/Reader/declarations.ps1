#requires -Version 7.0
using namespace System.Management.Automation.Language
<#
.SYNOPSIS
Writes the declarations of the PowerShell scripts under folders as JSON, for rac design inspect.
.DESCRIPTION
Each .psm1 and .ps1 file is parsed by PowerShell's own parser, as PowerShell parses it before it runs it: no module is
imported and nothing runs. A class may name types that only its module loads, such as its C# types, so an unknown type
is not an error here. A file with any other error has the first one, with its line and column, and no types.

Lines and columns count from 1. Types are written as the source writes them, such as IReadOnlyList[string].
.PARAMETER Output
The JSON file to write.
.PARAMETER Folder
The folders to read, relative to the current one.
#>
param(
    [Parameter(Mandatory, Position = 0)][string]$Output,
    [Parameter(Mandatory, Position = 1, ValueFromRemainingArguments)][string[]]$Folder
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The version of what this script writes, which PowerShellReader.Version must be.
$version = '1.0.0'

function Get-TypeText($Constraint) { if ($Constraint) { $Constraint.TypeName.FullName } else { $null } }

function ConvertTo-MemberRecord([MemberAst]$Member) {
    $common = [ordered]@{ name = $Member.Name; line = $Member.Extent.StartLineNumber; column = $Member.Extent.StartColumnNumber }
    if ($Member -is [PropertyMemberAst]) {
        $common.kind = 'property'
        $common.type = Get-TypeText $Member.PropertyType
        $common.hidden = $Member.IsHidden
        $common.static = $Member.IsStatic
        $common.value = if ($Member.InitialValue) { $Member.InitialValue.Extent.Text } else { $null }
        return $common
    }
    $common.kind = if ($Member.IsConstructor) { 'constructor' } else { 'method' }
    $common.type = Get-TypeText $Member.ReturnType
    $common.hidden = $Member.IsHidden
    $common.static = $Member.IsStatic
    $common.parameters = @(foreach ($parameter in $Member.Parameters) {
            [ordered]@{
                name    = $parameter.Name.VariablePath.UserPath
                line    = $parameter.Extent.StartLineNumber
                column  = $parameter.Extent.StartColumnNumber
                type    = Get-TypeText ($parameter.Attributes | Where-Object { $_ -is [TypeConstraintAst] } | Select-Object -First 1)
                default = $null -ne $parameter.DefaultValue
            }
        })
    $common
}

function Read-ScriptFile([string]$Path, [string]$Shown) {
    $tokens = $null
    $errors = $null
    $ast = [Parser]::ParseFile($Path, [ref]$tokens, [ref]$errors)
    $real = @($errors | Where-Object ErrorId -NE 'TypeNotFound')
    if ($real.Count) {
        $first = $real[0]
        return [ordered]@{ path = $Shown; error = "($($first.Extent.StartLineNumber),$($first.Extent.StartColumnNumber)): $($first.Message)" }
    }
    $statements = @($ast.BeginBlock, $ast.ProcessBlock, $ast.EndBlock | Where-Object { $_ } | ForEach-Object { $_.Statements })
    [ordered]@{
        path       = $Shown
        error      = $null
        namespaces = @($ast.UsingStatements | Where-Object UsingStatementKind -EQ 'Namespace' | ForEach-Object { $_.Name.Value })
        types      = @(foreach ($type in $statements | Where-Object { $_ -is [TypeDefinitionAst] }) {
                [ordered]@{
                    kind    = if ($type.IsEnum) { 'enum' } elseif ($type.IsInterface) { 'interface' } else { 'class' }
                    name    = $type.Name
                    line    = $type.Extent.StartLineNumber
                    column  = $type.Extent.StartColumnNumber
                    bases   = @($type.BaseTypes | ForEach-Object { $_.TypeName.FullName })
                    members = @($type.Members | ForEach-Object { ConvertTo-MemberRecord $_ })
                }
            })
        functions  = @(foreach ($function in $statements | Where-Object { $_ -is [FunctionDefinitionAst] }) {
                [ordered]@{ name = $function.Name; line = $function.Extent.StartLineNumber; column = $function.Extent.StartColumnNumber }
            })
    }
}

$base = (Get-Location).Path
$paths = [Collections.Generic.List[string]]::new()
foreach ($root in $Folder) {
    if (-not (Test-Path -LiteralPath $root -PathType Container)) { continue }
    foreach ($file in Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object Extension -In '.psm1', '.ps1') {
        $paths.Add([IO.Path]::GetRelativePath($base, $file.FullName).Replace('\', '/'))
    }
}
$sorted = [string[]]$paths.ToArray()
[Array]::Sort($sorted, [StringComparer]::Ordinal)
$files = @(foreach ($path in $sorted) { Read-ScriptFile -Path ([IO.Path]::Combine($base, $path)) -Shown $path })
$json = [ordered]@{ reader = $version; files = $files } | ConvertTo-Json -Depth 20 -Compress
[IO.File]::WriteAllText([IO.Path]::Combine($base, $Output), $json + "`n", [Text.UTF8Encoding]::new($false))
