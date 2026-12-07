<#
.SYNOPSIS
Writes the winget manifests for a WinMeter release.

.DESCRIPTION
Takes the manifests of the version kept under manifests\i\imariman\WinMeter and updates
PackageVersion, InstallerUrl, InstallerSha256, ReleaseNotesUrl and ReleaseDate for the new
version. Descriptions, tags and the rest are carried over as they are.

The SHA256 comes from -InstallerPath when it is given. Otherwise it is the digest GitHub shows
for the WinMeter.exe asset of the release, so nothing is downloaded and the download count of
the release does not change.

ReleaseDate is the date GitHub published the release. Only when the release cannot be read and
-InstallerPath is given does it fall back to today's UTC date, with a warning. Set GITHUB_TOKEN
to read the release with a token.

Each field must appear at most once per manifest file. A manifest with several installers needs
its URLs and hashes updated by hand.

Without -OutputPath, the new version folder replaces the current one in the repository.
With -OutputPath, the manifests are written to <OutputPath>\manifests\i\imariman\WinMeter\<Version>,
the same path they have in microsoft/winget-pkgs, and the repository is left as it is.

This script submits nothing to microsoft/winget-pkgs.

.EXAMPLE
.\packaging\winget\Update-WingetManifest.ps1 -Version 0.4.0

.EXAMPLE
.\packaging\winget\Update-WingetManifest.ps1 -Version v0.4.0 -InstallerPath publish\WinMeter.exe -OutputPath winget-manifests
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $Version,

    [string] $InstallerPath,

    [string] $OutputPath
)

$ErrorActionPreference = 'Stop'

$repo = 'imariman/win-meter'
$assetName = 'WinMeter.exe'
$packagePath = 'manifests\i\imariman\WinMeter'
$packageRoot = Join-Path $PSScriptRoot $packagePath

$Version = $Version.Trim().TrimStart('v', 'V')
if ($Version -notmatch '^\d+(\.\d+){1,3}(-[0-9A-Za-z.-]+)?$') {
    throw "Version '$Version' does not look like 0.4.0."
}
$tag = "v$Version"

$current = @(Get-ChildItem -LiteralPath $packageRoot -Directory)
if ($current.Count -ne 1) {
    throw "Expected one version folder under $packageRoot, found $($current.Count)."
}
$current = $current[0]

$headers = @{ 'User-Agent' = 'win-meter-winget-manifest'; 'Accept' = 'application/vnd.github+json' }
if ($env:GITHUB_TOKEN) { $headers['Authorization'] = "Bearer $env:GITHUB_TOKEN" }
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$release = $null
try {
    $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$repo/releases/tags/$tag" -Headers $headers
}
catch {
    if (-not $InstallerPath) {
        throw "Could not read release $tag from GitHub: $($_.Exception.Message)"
    }
    Write-Warning "Could not read release $tag from GitHub, so ReleaseDate is today's UTC date. $($_.Exception.Message)"
}

if ($InstallerPath) {
    $sha256 = (Get-FileHash -LiteralPath $InstallerPath -Algorithm SHA256).Hash.ToUpperInvariant()
}
else {
    $asset = @($release.assets | Where-Object { $_.name -eq $assetName })
    if ($asset.Count -ne 1) {
        throw "Release $tag has no $assetName asset. Wait for the release workflow to attach it."
    }
    if ("$($asset[0].digest)" -notmatch '^sha256:([0-9A-Fa-f]{64})$') {
        throw "GitHub shows no SHA256 digest for $assetName in $tag. Download it and pass -InstallerPath."
    }
    $sha256 = $Matches[1].ToUpperInvariant()
}

$releaseDate = $null
if ($release -and $release.published_at) {
    $published = $release.published_at
    if ($published -is [DateTime]) {
        $releaseDate = $published.ToUniversalTime().ToString('yyyy-MM-dd')
    }
    else {
        $releaseDate = [DateTimeOffset]::Parse("$published", [Globalization.CultureInfo]::InvariantCulture).UtcDateTime.ToString('yyyy-MM-dd')
    }
}
elseif ($release) {
    Write-Warning "Release $tag has no publish date yet, so ReleaseDate is today's UTC date."
}
if (-not $releaseDate) {
    $releaseDate = [DateTime]::UtcNow.ToString('yyyy-MM-dd')
}

$fields = [ordered]@{
    PackageVersion  = $Version
    InstallerUrl    = "https://github.com/$repo/releases/download/$tag/$assetName"
    InstallerSha256 = $sha256
    ReleaseNotesUrl = "https://github.com/$repo/releases/tag/$tag"
    ReleaseDate     = $releaseDate
}

# Rewrite the value of each field, wherever it sits in the YAML ("Key: value" or "- Key: value").
# A field that appears twice in one file (two installers, say) would get the same value twice,
# so that stops the script instead.
$replaced = @{}
$texts = [ordered]@{}
foreach ($file in Get-ChildItem -LiteralPath $current.FullName -Filter '*.yaml') {
    $text = [IO.File]::ReadAllText($file.FullName)
    foreach ($name in $fields.Keys) {
        $pattern = "(?m)^([ \t-]*$name[ \t]*:[ \t]*)[^\r\n]*"
        $hits = [regex]::Matches($text, $pattern).Count
        if ($hits -gt 1) {
            throw "$name appears $hits times in $($file.Name). This script updates one value per file: update a manifest with several installers by hand."
        }
        if ($hits -eq 1) {
            $text = [regex]::Replace($text, $pattern, '${1}' + $fields[$name].Replace('$', '$$'))
            $replaced[$name] = $true
        }
    }
    $texts[$file.Name] = $text
}
foreach ($name in $fields.Keys) {
    if (-not $replaced[$name]) { throw "No manifest under $($current.FullName) has a $name field." }
}

if ($OutputPath) {
    $OutputPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
    $target = Join-Path (Join-Path $OutputPath $packagePath) $Version
}
else {
    $target = Join-Path $packageRoot $Version
}
New-Item -ItemType Directory -Path $target -Force | Out-Null

$utf8 = New-Object System.Text.UTF8Encoding $false
foreach ($name in $texts.Keys) {
    [IO.File]::WriteAllText((Join-Path $target $name), $texts[$name], $utf8)
}

if (-not $OutputPath -and $current.FullName -ne (Get-Item -LiteralPath $target).FullName) {
    Remove-Item -LiteralPath $current.FullName -Recurse
    Write-Host "Replaced $($current.Name) with $Version."
}

Write-Host "Wrote the $Version manifests to $target"
Write-Host "InstallerSha256: $sha256"
Write-Host "Next: winget validate --manifest `"$target`""
