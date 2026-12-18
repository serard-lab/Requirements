#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Save-GitHubFolder {
    <#
    .SYNOPSIS
    Downloads every file of a folder of a GitHub repository, at one commit, into a local folder.
    .DESCRIPTION
    Uses the GitHub CLI, gh, which must be installed and signed in for private repositories. The files keep their paths
    below the folder. A file that exists in the destination is replaced. Returns one object per file, and throws when a
    download fails.
    .PARAMETER Repository
    The repository, as owner/name.
    .PARAMETER Ref
    The commit, branch or tag. A commit gives the same files every time.
    .PARAMETER Folder
    The folder inside the repository, such as Net/FrenchExDev/Result.
    .PARAMETER Destination
    The local folder that receives the files.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$Repository,
        [Parameter(Mandatory)][string]$Ref,
        [Parameter(Mandatory)][string]$Folder,
        [Parameter(Mandatory)][string]$Destination
    )
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw 'The GitHub CLI, gh, is not installed.' }
    $Folder = $Folder.Trim('/')
    $tree = gh api "repos/$Repository/git/trees/$($Ref)?recursive=1" | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0) { throw "Cannot read the tree of $Repository at $Ref." }
    if ($tree.truncated) {
        # A large repository gives a partial list. The folder's own tree is then read through its parents.
        $sha = $Ref
        foreach ($part in $Folder.Split('/')) {
            $entries = gh api "repos/$Repository/git/trees/$sha" | ConvertFrom-Json
            if ($LASTEXITCODE -ne 0) { throw "Cannot read the tree $sha of $Repository." }
            $sha = ($entries.tree | Where-Object { $_.path -eq $part -and $_.type -eq 'tree' }).sha
            if (-not $sha) { throw "$Folder is not a folder of $Repository at $Ref." }
        }
        $tree = gh api "repos/$Repository/git/trees/$($sha)?recursive=1" | ConvertFrom-Json
        $files = @($tree.tree | Where-Object type -eq 'blob' | ForEach-Object path)
    }
    else {
        $files = @($tree.tree | Where-Object { $_.type -eq 'blob' -and $_.path.StartsWith("$Folder/") } | ForEach-Object { $_.path.Substring($Folder.Length + 1) })
    }
    if (-not $files.Count) { throw "$Folder holds no file in $Repository at $Ref." }
    foreach ($file in $files) {
        $target = [IO.Path]::Combine($Destination, $file)
        if ($PSCmdlet.ShouldProcess($target, "Download $Folder/$file")) {
            New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
            # The raw form keeps the bytes as they are, line endings included.
            gh api -H 'Accept: application/vnd.github.raw' "repos/$Repository/contents/$Folder/$($file)?ref=$Ref" > $target
            if ($LASTEXITCODE -ne 0) { throw "Cannot download $Folder/$file." }
        }
        [pscustomobject]@{ Path = $file; Destination = $target }
    }
}

Export-ModuleMember -Function 'Save-GitHubFolder'
