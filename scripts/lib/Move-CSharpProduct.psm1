#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Move-CSharpProduct {
    <#
    .SYNOPSIS
    Groups the C# projects of an example in one folder, as the example's other languages have theirs.
    .DESCRIPTION
    The C# projects of an example are <Name>.CSharp and the <Name>.CSharp.* folders beside it, such as
    examples/Builder/Builder.CSharp.Generator and Builder.CSharp.Tests. They move into examples/<Name>/<Name>.CSharp,
    under the same names, so the product becomes examples/Builder/Builder.CSharp/Builder.CSharp. Their bin and obj
    folders are deleted first: the next build makes them again, and obj holds the old paths. The projects keep their
    references to each other, which stay beside each other. The references from elsewhere, such as the .Rac project
    and the solution, are left to the caller. Returns one object per moved folder. An example already grouped returns
    nothing.
    .PARAMETER WorkspaceRoot
    The repository that holds the example.
    .PARAMETER Example
    The example's folder, such as examples/Builder, absolute or relative to WorkspaceRoot.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Example
    )
    $folder = if ([IO.Path]::IsPathRooted($Example)) { $Example } else { [IO.Path]::Combine($WorkspaceRoot, $Example) }
    if (-not (Test-Path -LiteralPath $folder -PathType Container)) { throw "No example folder at $folder." }
    $folder = (Resolve-Path -LiteralPath $folder).ProviderPath
    $product = "$(Split-Path $folder -Leaf).CSharp"
    $group = [IO.Path]::Combine($folder, $product)
    if (Test-Path -LiteralPath ([IO.Path]::Combine($group, $product, "$product.csproj"))) { return }
    if (-not (Test-Path -LiteralPath ([IO.Path]::Combine($group, "$product.csproj")))) {
        throw "$folder has no C# product: $product/$product.csproj is missing."
    }
    $projects = @(Get-ChildItem -LiteralPath $folder -Directory | Where-Object {
        ($_.Name -eq $product -or $_.Name -like "$product.*") -and (Test-Path -LiteralPath ([IO.Path]::Combine($_.FullName, "$($_.Name).csproj")))
    })
    if (-not $PSCmdlet.ShouldProcess($group, "Move $($projects.Name -join ', ') into")) { return }

    foreach ($project in $projects) {
        foreach ($output in 'bin', 'obj') {
            $path = [IO.Path]::Combine($project.FullName, $output)
            if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
        }
    }
    # The product's folder becomes the group, so it moves aside first.
    $aside = [IO.Path]::Combine($folder, "$product.moving")
    if (Test-Path -LiteralPath $aside) { throw "$aside is in the way: a move was interrupted. Put it back as $group first." }
    Move-Item -LiteralPath $group -Destination $aside
    $null = New-Item -ItemType Directory -Path $group
    foreach ($project in $projects) {
        $from = if ($project.Name -eq $product) { $aside } else { $project.FullName }
        $to = [IO.Path]::Combine($group, $project.Name)
        Move-Item -LiteralPath $from -Destination $to
        [pscustomobject]@{ Project = $project.Name; From = $project.FullName; To = $to }
    }
}

Export-ModuleMember -Function 'Move-CSharpProduct'
