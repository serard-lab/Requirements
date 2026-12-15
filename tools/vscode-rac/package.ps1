$ErrorActionPreference = 'Stop'
& node (Join-Path $PSScriptRoot 'build.cjs')
if ($LASTEXITCODE) { throw 'Renderer build failed' }
$manifest = Get-Content -Raw (Join-Path $PSScriptRoot 'package.json') | ConvertFrom-Json
$path = Join-Path $PSScriptRoot "$($manifest.name)-$($manifest.version).vsix"
$stream = [IO.File]::Create($path)
$zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
function Add-PackageText([string]$name, [string]$content) {
    $writer = [IO.StreamWriter]::new($zip.CreateEntry($name).Open())
    try { $writer.Write($content) } finally { $writer.Dispose() }
}
try {
    Add-PackageText '[Content_Types].xml' @"
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="json" ContentType="application/json"/>
  <Default Extension="js" ContentType="application/javascript"/>
  <Default Extension="cjs" ContentType="application/javascript"/>
  <Default Extension="dll" ContentType="application/octet-stream"/>
  <Default Extension="wasm" ContentType="application/wasm"/>
  <Default Extension="css" ContentType="text/css"/>
  <Default Extension="md" ContentType="text/markdown"/>
  <Default Extension="vsixmanifest" ContentType="text/xml"/>
</Types>
"@
    Add-PackageText 'extension.vsixmanifest' @"
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011">
  <Metadata>
    <Identity Language="en-US" Id="$($manifest.name)" Version="$($manifest.version)" Publisher="$($manifest.publisher)"/>
    <DisplayName>$($manifest.displayName)</DisplayName>
    <Description xml:space="preserve">$($manifest.description)</Description>
    <Properties><Property Id="Microsoft.VisualStudio.Code.Engine" Value="$($manifest.engines.vscode)"/></Properties>
  </Metadata>
  <Installation><InstallationTarget Id="Microsoft.VisualStudio.Code"/></Installation>
  <Dependencies/>
  <Assets><Asset Type="Microsoft.VisualStudio.Code.Manifest" Path="extension/package.json" Addressable="true"/></Assets>
</PackageManifest>
"@
    foreach ($file in 'package.json','README.md','extension.js','trace.js','diagram.js','source-edit.js') {
        Add-PackageText "extension/$file" (Get-Content -Raw (Join-Path $PSScriptRoot $file))
    }
    foreach ($file in 'render.cjs','glsp-host.cjs','glsp-webview.js','glsp-webview.css','index_bg.wasm','ShiftState.dll','ShiftState.deps.json','ShiftState.runtimeconfig.json','NOTICE.md') {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $PSScriptRoot "dist/$file"), "extension/dist/$file") | Out-Null
    }
} finally {
    $zip.Dispose()
    $stream.Dispose()
}
Write-Output $path
