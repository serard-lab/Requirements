#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
# Windows PowerShell does not load the zip classes by itself.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

function New-RacLinksPackage {
    <#
    .SYNOPSIS
    Builds the RaC Links extension of a workspace and packs it into an offline VSIX, then returns its path.
    .DESCRIPTION
    Runs build.cjs in tools/vscode-rac, which needs Node.js and the npm packages, then writes
    <name>-<version>.vsix in tools/vscode-rac/vsix_builds and replaces any file of that name. The VSIX is
    assembled in the temporary folder and moved into place only when it is complete.
    .PARAMETER WorkspaceRoot
    Repository that holds tools/vscode-rac and the LICENSE file shipped with the extension.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([string])]
    param([Parameter(Mandatory)][string]$WorkspaceRoot)

    # The .NET file calls below ignore PowerShell's current location, so the root must be absolute.
    $root = (Get-Item -LiteralPath $WorkspaceRoot -Force).FullName
    $extension = Join-Path $root 'tools/vscode-rac'
    $manifest = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $extension 'package.json') | ConvertFrom-Json
    $builds = Join-Path $extension 'vsix_builds'
    $path = Join-Path $builds "$($manifest.name)-$($manifest.version).vsix"
    if (-not $PSCmdlet.ShouldProcess($path, 'Build the extension and pack it')) { return }

    # The build log goes to the host, so that the path is the only output.
    & node (Join-Path $extension 'build.cjs') | Out-Host
    if ($LASTEXITCODE) { throw "The extension build failed with exit code $LASTEXITCODE." }

    $partial = Join-Path ([IO.Path]::GetTempPath()) ('rac-links-' + [guid]::NewGuid().ToString('N') + '.vsix')
    try {
        $stream = [IO.File]::Create($partial)
        $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
        try {
            Add-PackageText $zip '[Content_Types].xml' @"
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="json" ContentType="application/json"/>
  <Default Extension="js" ContentType="application/javascript"/>
  <Default Extension="cjs" ContentType="application/javascript"/>
  <Default Extension="dll" ContentType="application/octet-stream"/>
  <Default Extension="wasm" ContentType="application/wasm"/>
  <Default Extension="css" ContentType="text/css"/>
  <Default Extension="md" ContentType="text/markdown"/>
  <Default Extension="txt" ContentType="text/plain"/>
  <Default Extension="vsixmanifest" ContentType="text/xml"/>
</Types>
"@
            Add-PackageText $zip 'extension.vsixmanifest' @"
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011">
  <Metadata>
    <Identity Language="en-US" Id="$($manifest.name)" Version="$($manifest.version)" Publisher="$($manifest.publisher)"/>
    <DisplayName>$($manifest.displayName)</DisplayName>
    <Description xml:space="preserve">$($manifest.description)</Description>
    <Properties><Property Id="Microsoft.VisualStudio.Code.Engine" Value="$($manifest.engines.vscode)"/></Properties>
    <License>extension/LICENSE.txt</License>
  </Metadata>
  <Installation><InstallationTarget Id="Microsoft.VisualStudio.Code"/></Installation>
  <Dependencies/>
  <Assets>
    <Asset Type="Microsoft.VisualStudio.Code.Manifest" Path="extension/package.json" Addressable="true"/>
    <Asset Type="Microsoft.VisualStudio.Services.Content.License" Path="extension/LICENSE.txt" Addressable="true"/>
  </Assets>
</PackageManifest>
"@
            foreach ($file in 'package.json', 'README.md', 'extension.js', 'trace.js', 'diagram.js', 'design.js', 'design-model.js', 'design-rpc.js') {
                Add-PackageText $zip "extension/$file" (Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $extension $file))
            }
            Add-PackageText $zip 'extension/LICENSE.txt' (Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $root 'LICENSE'))
            foreach ($file in 'render.cjs', 'glsp-host.cjs', 'glsp-webview.js', 'glsp-webview.css', 'index_bg.wasm', 'ShiftState.dll', 'ShiftState.deps.json', 'ShiftState.runtimeconfig.json', 'NOTICE.md') {
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $extension "dist/$file"), "extension/dist/$file") | Out-Null
            }
        }
        finally {
            $zip.Dispose()
            $stream.Dispose()
        }
        New-Item -ItemType Directory -Force -Path $builds -Confirm:$false | Out-Null
        Move-Item -LiteralPath $partial -Destination $path -Force -Confirm:$false
    }
    finally {
        if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Force -Confirm:$false }
    }
    Write-Output $path
}

function Add-PackageText {
    param([IO.Compression.ZipArchive]$Zip, [string]$Name, [string]$Content)
    # StreamWriter writes UTF-8 without a byte order mark in both PowerShell editions.
    $writer = [IO.StreamWriter]::new($Zip.CreateEntry($Name).Open())
    try { $writer.Write($Content) } finally { $writer.Dispose() }
}

Export-ModuleMember -Function 'New-RacLinksPackage'
