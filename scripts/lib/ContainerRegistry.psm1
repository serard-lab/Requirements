#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
if ($PSVersionTable.PSEdition -eq 'Desktop') { [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12 }
$script:client = [Net.Http.HttpClient]::new()
$script:tokens = @{}

function ConvertFrom-ImageName {
    <#
    .SYNOPSIS
    Splits an image name into its registry address, repository and tag.
    .PARAMETER Image
    Image name with a tag. A name without a registry is on Docker Hub.
    #>
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Image)
    if ($Image -notmatch '^(?<path>.+):(?<tag>[\w][\w.-]*)$') { throw "Image '$Image' has no tag." }
    $tag = $Matches.tag
    $parts = $Matches.path -split '/', 2
    $registry = 'docker.io'
    $repository = $Matches.path
    if ($parts.Count -eq 2 -and ($parts[0] -match '[.:]' -or $parts[0] -eq 'localhost')) { $registry, $repository = $parts }
    if ($registry -eq 'docker.io') {
        $registry = 'registry-1.docker.io'
        if ($repository -notlike '*/*') { $repository = "library/$repository" }
    }
    return [pscustomobject]@{ Registry = $registry; Repository = $repository; Tag = $tag }
}

function Invoke-Registry {
    <#
    .SYNOPSIS
    Sends an anonymous request to a registry, and gets the token that public registries ask for.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Method,
        [Parameter(Mandatory)][string]$Uri,
        [Parameter(Mandatory)][string]$Repository
    )
    foreach ($attempt in 1, 2) {
        $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::new($Method), $Uri)
        # An index comes first, so the digest covers every processor architecture.
        foreach ($type in 'application/vnd.oci.image.index.v1+json', 'application/vnd.docker.distribution.manifest.list.v2+json',
            'application/vnd.oci.image.manifest.v1+json', 'application/vnd.docker.distribution.manifest.v2+json') { $request.Headers.Accept.ParseAdd($type) }
        $key = "$(([uri]$Uri).Host)/$Repository"
        if ($script:tokens[$key]) { $request.Headers.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $script:tokens[$key]) }
        $response = $script:client.SendAsync($request).GetAwaiter().GetResult()
        if ($response.IsSuccessStatusCode) { return $response }
        $challenge = "$($response.Headers.WwwAuthenticate)"
        if ($attempt -eq 2 -or [int]$response.StatusCode -ne 401 -or $challenge -notmatch 'realm="(https://[^"]+)"') {
            throw "$Method $Uri failed: $([int]$response.StatusCode) $($response.ReasonPhrase)"
        }
        $realm = $Matches[1]
        $service = if ($challenge -match 'service="([^"]+)"') { $Matches[1] } else { '' }
        $query = "service=$([uri]::EscapeDataString($service))&scope=$([uri]::EscapeDataString("repository:${Repository}:pull"))"
        $answer = $script:client.GetStringAsync("${realm}?$query").GetAwaiter().GetResult() | ConvertFrom-Json
        $script:tokens[$key] = if ($answer.PSObject.Properties['token']) { $answer.token } else { $answer.access_token }
    }
}

function Get-ImageDigest {
    <#
    .SYNOPSIS
    Returns the digest that a tag has now in its registry.
    .PARAMETER Image
    Image name with a tag.
    #>
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)][string]$Image)
    $name = ConvertFrom-ImageName $Image
    $response = Invoke-Registry HEAD "https://$($name.Registry)/v2/$($name.Repository)/manifests/$($name.Tag)" $name.Repository
    $digest = "$($response.Headers.GetValues('Docker-Content-Digest'))"
    if ($digest -notmatch '^sha256:[0-9a-f]{64}$') { throw "The registry of $Image returned no usable digest." }
    return $digest
}

function Get-NewerImageTag {
    <#
    .SYNOPSIS
    Returns the tags that have the same form as an image's tag and a higher version, highest first.
    .PARAMETER Image
    Image name with a tag, such as docker.io/library/php:8.5-cli.
    #>
    [CmdletBinding()]
    [OutputType([string[]])]
    param([Parameter(Mandatory)][string]$Image)
    $name = ConvertFrom-ImageName $Image
    # Only the numbers may differ, so previews and other variants do not match.
    $form = '^' + ([regex]::Escape($name.Tag) -replace '\d+', '(\d+)') + '$'
    $numbers = { param($tag) , @([regex]::Match($tag, $form).Groups | Select-Object -Skip 1 | ForEach-Object { [long]$_.Value }) }
    $current = & $numbers $name.Tag
    $newer = [Collections.Generic.List[object]]::new()
    $next = "https://$($name.Registry)/v2/$($name.Repository)/tags/list?n=1000"
    while ($next) {
        $response = Invoke-Registry GET $next $name.Repository
        $page = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
        foreach ($tag in $page.tags) {
            if ($tag -notmatch $form) { continue }
            $values = & $numbers $tag
            for ($i = 0; $i -lt $current.Count -and $values[$i] -eq $current[$i]; $i++) { }
            if ($i -lt $current.Count -and $values[$i] -gt $current[$i]) {
                $newer.Add([pscustomobject]@{ Tag = $tag; Order = ($values | ForEach-Object { $_.ToString('D12') }) -join '.' })
            }
        }
        $link = $null
        $next = if ($response.Headers.TryGetValues('Link', [ref]$link) -and "$link" -match '<([^>]+)>;\s*rel="?next') { [uri]::new([uri]$next, $Matches[1]).AbsoluteUri }
    }
    return @($newer | Sort-Object Order -Descending | ForEach-Object { $_.Tag })
}

Export-ModuleMember -Function 'ConvertFrom-ImageName', 'Get-ImageDigest', 'Get-NewerImageTag'
