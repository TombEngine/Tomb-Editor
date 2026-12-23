<#
.SYNOPSIS
    Packs a stable release of the suite for TombEngine/TombEditorReleases, with the delta from the release before it, and gathers the files to
    upload. It uploads nothing.

.DESCRIPTION
    The release workflow (.github/workflows/release.yml) runs it; it runs the same way on a developer machine.

    1. The version must be newer than every Velopack release of the stable channel, and its tag (v<Version>) must be free in TombEditorReleases.
    2. The latest stable release is downloaded (vpk download github), so vpk can make the delta. The first Velopack release has nothing to
       download: the repository holds only the releases of the old NSIS installer, which have no feed.
    3. The release notes are the newest section of Installer/Changes.txt when its heading names this version (Version 2.1); otherwise the
       commits since the previous release (its notes name its commit), or none for the first one. The commit of this release ends them.
    4. Pack-Suite.ps1 packs the release into the output folder.
    5. The files of this version and the feed files are copied to the upload folder; the downloaded package of the previous release stays out.

    It reads the public GitHub API, with the token in GH_TOKEN or GITHUB_TOKEN when there is one (a token only raises the rate limit).

.PARAMETER Version
    The version of the release, three numbers (2.1.57).

.PARAMETER OutputDir
    The folder of the releases: the download goes there, and so does the pack. Default: artifacts\velopack\release below the repository.

.PARAMETER UploadDir
    The folder of the files to upload, emptied first. Default: artifacts\velopack\upload below the repository.

.PARAMETER Commit
    The commit the release is built from, named in the release notes.

.PARAMETER RepoUrl
    The repository of the releases. Default: https://github.com/TombEngine/TombEditorReleases

.PARAMETER SkipDownload
    Uses the releases that the output folder holds already instead of downloading the latest one. For a trial on a developer machine.

.EXAMPLE
    ./Installer/Velopack/Pack-Release.ps1 -Version 2.1.57 -Commit (git rev-parse HEAD)
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,

    [string]$OutputDir,

    [string]$UploadDir,

    [ValidatePattern('^([0-9a-f]{7,40})?$')]
    [string]$Commit,

    [string]$RepoUrl = 'https://github.com/TombEngine/TombEditorReleases',

    [switch]$SkipDownload
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$channel = 'stable'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path

if (-not $OutputDir) { $OutputDir = Join-Path $repo 'artifacts\velopack\release' }
if (-not $UploadDir) { $UploadDir = Join-Path $repo 'artifacts\velopack\upload' }

$OutputDir = $PSCmdlet.GetUnresolvedProviderPathFromPSPath($OutputDir)
$UploadDir = $PSCmdlet.GetUnresolvedProviderPathFromPSPath($UploadDir)

if ($RepoUrl -notmatch '^https://github\.com/([^/]+)/([^/]+?)/?$') { throw "$RepoUrl is not the address of a GitHub repository." }

$api = "https://api.github.com/repos/$($Matches[1])/$($Matches[2])"
$token = if ($env:GH_TOKEN) { $env:GH_TOKEN } elseif ($env:GITHUB_TOKEN) { $env:GITHUB_TOKEN } else { $null }
$headers = @{ 'Accept' = 'application/vnd.github+json'; 'User-Agent' = 'TombEditor-release' }

if ($token) { $headers['Authorization'] = "Bearer $token" }

# Reads the API; a missing resource is $null, and any other failure stops the script.
function Invoke-GitHub([string]$path)
{
    try
    {
        Invoke-RestMethod -Uri "$api/$path" -Headers $headers
    }
    catch
    {
        $response = if ($_.Exception.PSObject.Properties['Response']) { $_.Exception.Response } else { $null }

        if ($response -and [int]$response.StatusCode -eq 404) { return $null }

        throw "GitHub did not answer $api/${path}: $($_.Exception.Message)"
    }
}

# 1. The tag must be free: a release never replaces another.
$tag = "v$Version"

if (Invoke-GitHub "git/ref/tags/$tag") { throw "The tag $tag exists in $RepoUrl already. Every release needs a new version." }

# 2. The latest stable release, for the delta. The releases of the NSIS installer have no feed file, so the first Velopack release finds none.
New-Item -ItemType Directory -Force $OutputDir | Out-Null

$feedName = "releases.$channel.json"

# The API lists the newest first. It answers with the whole list as one object; the parentheses pass its releases on one by one.
$previousRelease = @((Invoke-GitHub 'releases?per_page=100') | Where-Object { -not $_.draft -and -not $_.prerelease } |
    Where-Object { @($_.assets | Where-Object { $_.name -eq $feedName }).Count -gt 0 }) | Select-Object -First 1
$hasFeed = $null -ne $previousRelease

Push-Location $repo

try
{
    & dotnet tool restore | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'The vpk tool could not be restored (dotnet tool restore).' }

    if ($SkipDownload)
    {
        Write-Host "Using the releases in $OutputDir, without a download."
    }
    elseif ($hasFeed)
    {
        Write-Host "Downloading the latest stable release from $RepoUrl..."

        $downloadArguments = @('vpk', 'download', 'github', '--repoUrl', $RepoUrl, '--channel', $channel, '--outputDir', $OutputDir)
        if ($token) { $downloadArguments += @('--token', $token) }

        & dotnet @downloadArguments
        if ($LASTEXITCODE -ne 0) { throw 'vpk download failed.' }
    }
    else
    {
        Write-Host "$RepoUrl has no Velopack release of the $channel channel yet: this is the first one, without a delta."
    }
}
finally
{
    Pop-Location
}

# Every release of the channel is newer than the one before. The download writes only the full package of the latest release, so its name
# tells the version; vpk itself would only ask on the console before it writes over a release.
$previous = @(Get-ChildItem -LiteralPath $OutputDir -File -Filter "TombEngine.TombEditor-*-$channel-full.nupkg" |
    Where-Object { $_.Name -match "^TombEngine\.TombEditor-(\d+\.\d+\.\d+)-$channel-full\.nupkg$" } | ForEach-Object { [version]$Matches[1] })

if ($previous.Count -gt 0)
{
    $latest = ($previous | Measure-Object -Maximum).Maximum

    if ([version]$Version -le $latest) { throw "$Version is not newer than the latest release, $latest." }

    Write-Host "The latest release is $latest."
}

# 3. The release notes: the section of the change log for this version, or else the commits since the previous release, and the commit.
$changes = Get-Content (Join-Path $repo 'Installer\Changes.txt')
$next = @(for ($index = 1; $index -lt $changes.Count; $index++) { if ($changes[$index] -match '^Version ') { $index; break } })
$section = if ($next.Count -gt 0) { $changes[0..($next[0] - 1)] } else { $changes }
$baseVersion = ([version]$Version).ToString(2)

$notes = [System.Collections.Generic.List[string]]::new()
$notes.Add("Tomb Editor $Version.")
$notes.Add('')

$previousCommit = $null

if ($previousRelease -and $previousRelease.body -match 'Built from commit ([0-9a-f]{40})') { $previousCommit = $Matches[1] }

if ($section.Count -gt 0 -and $section[0] -match "^Version\s+$([regex]::Escape($baseVersion))(\.|\s|$)")
{
    $notes.AddRange([string[]]@($section | ForEach-Object { $_.TrimEnd() }))
}
elseif ($previousCommit -and $Commit)
{
    $previousErrorAction = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    $subjects = @(& git -C $repo log --no-merges --format=%s "$previousCommit..$Commit" 2>$null)
    $ErrorActionPreference = $previousErrorAction

    if ($LASTEXITCODE -eq 0 -and $subjects.Count -gt 0)
    {
        $notes.Add("Changes since $($previousRelease.tag_name):")
        $notes.Add('')

        foreach ($subject in $subjects | Select-Object -First 40)
        {
            $line = if ($subject.Length -gt 200) { $subject.Substring(0, 197) + '...' } else { $subject }
            $notes.Add("- $line")
        }

        if ($subjects.Count -gt 40) { $notes.Add("- and $($subjects.Count - 40) more commits") }
    }
}
elseif (-not $hasFeed)
{
    $notes.Add('The first release with the new installer, which keeps the tools up to date by itself.')
}

if ($Commit) { $notes.Add(''); $notes.Add("Built from commit $Commit of TombEngine/TombEditor.") }

$notesFile = Join-Path ([System.IO.Path]::GetTempPath()) "TombEditor-release-notes-$Version.md"
Set-Content -LiteralPath $notesFile -Value $notes -Encoding utf8

# 4. The pack.
try
{
    $revision = if ($Commit) { $Commit.Substring(0, [Math]::Min(7, $Commit.Length)) } else { '' }

    & (Join-Path $PSScriptRoot 'Pack-Suite.ps1') -Version $Version -Channel $channel -OutputDir $OutputDir -ReleaseNotes $notesFile `
        -SourceRevisionId $revision
}
finally
{
    Remove-Item -LiteralPath $notesFile -ErrorAction SilentlyContinue
}

# 5. What to upload: the files of this version and the feed files, not the downloaded package of the previous release.
if (Test-Path $UploadDir) { Remove-Item -Recurse -Force $UploadDir }
New-Item -ItemType Directory -Force $UploadDir | Out-Null

$files = @(Get-ChildItem -LiteralPath $OutputDir -File | Where-Object { $_.Extension -ne '.nupkg' -or $_.Name -like "*-$Version-*.nupkg" })
$files | Copy-Item -Destination $UploadDir

$required = @("TombEngine.TombEditor-$Version-$channel-full.nupkg", $feedName, "assets.$channel.json", "TombEngine.TombEditor-$channel-Setup.exe",
    "TombEngine.TombEditor-$channel-Portable.zip")

foreach ($name in $required)
{
    if (-not (Test-Path (Join-Path $UploadDir $name))) { throw "The pack wrote no $name." }
}

Write-Host "To upload, as release $tag of ${RepoUrl}:"
Get-ChildItem -LiteralPath $UploadDir -File | ForEach-Object { Write-Host ("  {0,-60} {1,10:N1} MB" -f $_.Name, ($_.Length / 1MB)) }
