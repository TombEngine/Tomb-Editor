<#
.SYNOPSIS
    Packs the IrisScript libraries of NG_Scripter.NET into the in-repo package folder Libs\NGScripter.

.DESCRIPTION
    TombLib.Scripting.IrisScript uses the IrisScript compiler and language service of the NG_Scripter.NET repository as packages from
    Libs\NGScripter, a folder feed that NuGet.config names, so a clone and CI build without that repository. The script:

    1. Packs IrisScript.Core, IrisScript.Compiler and IrisScript.LanguageService from a clean checkout of NG_Scripter.NET, with their symbols.
       IrisScript.Pack.targets adds the files that the suite copies from them: scripter_constants.txt and the grammar of the language service.
    2. Replaces the packages in Libs\NGScripter with the new ones.
    3. Sets IrisScriptVersion in Directory.Build.props and the source commit in Libs\NGScripter\README.md.

    The version names its source: <version of NG_Scripter.NET>-ng.<number of commits>.g<short commit>, such as 1.0.0-ng.25.gd2e7e49. It
    grows with every commit of a branch, so a refresh never reuses a version that NuGet has cached. Refresh at real milestones only.

.PARAMETER Source
    The checkout of NG_Scripter.NET. Default: NG_Scripter.NET beside the main checkout of the suite, also when the script runs from a worktree.

.PARAMETER AllowDirty
    Packs a checkout with uncommitted changes, for a trial only: the version gets a .dirty.<time> suffix, and such a refresh is never
    committed.

.PARAMETER Force
    Packs again under the version that IrisScriptVersion already names (the same commit). NuGet never extracts a version it has cached
    again, so a machine or a CI cache that restored the old packages keeps them: use it only before anyone restored that version.

.EXAMPLE
    ./Libs/Update-NGScripterPackages.ps1
#>
[CmdletBinding()]
param(
    [string]$Source,

    [switch]$AllowDirty,

    [switch]$Force
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

Add-Type -AssemblyName System.IO.Compression.FileSystem

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$destination = Join-Path $PSScriptRoot 'NGScripter'
$packTargets = Join-Path $PSScriptRoot 'IrisScript.Pack.targets'
$projects = @('IrisScript.Core', 'IrisScript.Compiler', 'IrisScript.LanguageService')

# Runs git in a folder and returns the lines of its standard output; its error output (warnings) is kept apart and shown only on a failure.
function Invoke-Git([string]$folder, [string[]]$arguments)
{
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'

    try { $all = @(& git -C $folder @arguments 2>&1) }
    finally { $ErrorActionPreference = $previous }

    $errors = @($all | Where-Object { $_ -is [System.Management.Automation.ErrorRecord] })
    $output = @($all | Where-Object { $_ -isnot [System.Management.Automation.ErrorRecord] } | ForEach-Object { "$_" })

    if ($LASTEXITCODE -ne 0) { throw "git $($arguments -join ' ') failed in ${folder}: $($errors -join ' ')" }

    $output
}

# The files that the suite copies from each package; a pack without them must not reach the folder.
$requiredData = @{
    'IrisScript.Core' = @('data/scripter_constants.txt')
    'IrisScript.LanguageService' = @('data/grammar/language-configuration.json', 'data/grammar/irisscript.tmLanguage.json')
}

function Assert-PackageData([string]$package, [string[]]$entries)
{
    $archive = [System.IO.Compression.ZipFile]::OpenRead($package)

    try
    {
        $names = @($archive.Entries | ForEach-Object { $_.FullName })

        foreach ($entry in $entries)
        {
            if ($names -notcontains $entry) { throw "$(Split-Path $package -Leaf) lacks $entry; check Libs\IrisScript.Pack.targets." }
        }
    }
    finally
    {
        $archive.Dispose()
    }
}

if (-not $Source)
{
    # The main checkout, also from a worktree of it (whose folder is .claude\worktrees\<name>).
    $commonDir = @(Invoke-Git $repo @('rev-parse', '--path-format=absolute', '--git-common-dir'))[0].Trim()
    $Source = Join-Path (Split-Path (Split-Path $commonDir -Parent) -Parent) 'NG_Scripter.NET'
}

$Source = $PSCmdlet.GetUnresolvedProviderPathFromPSPath($Source)

foreach ($project in $projects)
{
    if (-not (Test-Path -LiteralPath (Join-Path $Source "$project\$project.csproj"))) { throw "$Source is no checkout of NG_Scripter.NET: it lacks $project." }
}

$dirty = @(Invoke-Git $Source @('status', '--porcelain'))

if ($dirty.Count -gt 0 -and -not $AllowDirty) { throw "$Source has uncommitted changes; commit them there first, or pass -AllowDirty for a trial." }

# The version: the version that MSBuild gives the core project, the number of commits and the short commit.
Push-Location $Source

try
{
    # From the checkout, so its global.json picks the SDK, as for every pack below.
    $baseVersion = "$(& dotnet msbuild (Join-Path $Source 'IrisScript.Core\IrisScript.Core.csproj') -nologo -getProperty:Version -p:StanzaRepoRoot=none)".Trim()
}
finally
{
    Pop-Location
}

if ($LASTEXITCODE -ne 0 -or $baseVersion -notmatch '^\d+\.\d+\.\d+') { throw "The version of NG_Scripter.NET could not be read ($baseVersion)." }

# A prerelease of its own (1.0.0-beta) keeps its label before ours.
$separator = if ($baseVersion.Contains('-')) { '.' } else { '-' }

$commit = @(Invoke-Git $Source @('rev-parse', 'HEAD'))[0].Trim()
$shortCommit = $commit.Substring(0, 7)
$count = @(Invoke-Git $Source @('rev-list', '--count', 'HEAD'))[0].Trim()
$branch = @(Invoke-Git $Source @('rev-parse', '--abbrev-ref', 'HEAD'))[0].Trim()
$version = "$baseVersion${separator}ng.$count.g$shortCommit"

if ($branch -eq 'HEAD') { $branch = 'detached HEAD' }

if (@(Invoke-Git $Source @('branch', '-r', '--contains', $commit)).Count -eq 0)
{
    Write-Warning "Commit $shortCommit is on no remote branch of NG_Scripter.NET yet: push it, or nobody else can find the source of these packages."
}

if ($dirty.Count -gt 0) { $version += '.dirty.' + (Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss') }

# NuGet never extracts a version it has cached again, so a version is never packed twice with other content.
$propsText = [System.IO.File]::ReadAllText((Join-Path $repo 'Directory.Build.props'))
$current = [regex]::Match($propsText, '<IrisScriptVersion\b[^>]*>([^<]*)</IrisScriptVersion>').Groups[1].Value

if ($current -eq $version -and -not $Force) { throw "IrisScriptVersion is $version already: commit a change in NG_Scripter.NET first, or pass -Force before anyone restored this version." }

# 1. Pack into a fresh folder, apart from the build output of the checkout.
$work = Join-Path ([System.IO.Path]::GetTempPath()) "NGScripterPack-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Force $work | Out-Null

try
{
    # From the checkout, so its global.json picks the SDK.
    Push-Location $Source

    try
    {
        foreach ($project in $projects)
        {
            Write-Host "Packing $project $version..."

            # The style gate of NG_Scripter.NET (Stanza) stays off: it gates that repository's own builds, not a pack for a consumer.
            & dotnet pack (Join-Path $Source "$project\$project.csproj") -c Release -o $work -nologo -v:q -clp:ErrorsOnly `
                "-p:Version=$version" "-p:RepositoryCommit=$commit" -p:StanzaRepoRoot=none -p:ContinuousIntegrationBuild=true `
                -p:IncludeSymbols=true -p:SymbolPackageFormat=snupkg `
                "-p:CustomAfterMicrosoftCommonTargets=$packTargets" "-p:CustomAfterMicrosoftCommonCrossTargetingTargets=$packTargets"
            if ($LASTEXITCODE -ne 0) { throw "The pack of $project failed." }
        }
    }
    finally
    {
        Pop-Location
    }

    $packed = @(Get-ChildItem -LiteralPath $work -File | Where-Object { $_.Extension -in @('.nupkg', '.snupkg') })

    foreach ($project in $projects)
    {
        $package = Join-Path $work "$project.$version.nupkg"

        if (-not (Test-Path -LiteralPath $package)) { throw "The pack wrote no $project.$version.nupkg." }

        if ($requiredData.ContainsKey($project)) { Assert-PackageData $package $requiredData[$project] }
    }

    # 2. Exactly the new packages in the folder.
    New-Item -ItemType Directory -Force $destination | Out-Null

    Get-ChildItem -LiteralPath $destination -File | Where-Object { $_.Extension -in @('.nupkg', '.snupkg') } | Remove-Item
    $packed | Copy-Item -Destination $destination
}
finally
{
    Remove-Item -Recurse -Force -LiteralPath $work -ErrorAction SilentlyContinue
}

# 3. The version that the suite restores, and the source it came from.
function Update-TextFile([string]$path, [string]$pattern, [string]$replacement)
{
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $hasBom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $text = [System.IO.File]::ReadAllText($path)

    if (-not [regex]::IsMatch($text, $pattern)) { throw "$path holds no line to update ($pattern)." }

    [System.IO.File]::WriteAllText($path, [regex]::Replace($text, $pattern, $replacement), (New-Object System.Text.UTF8Encoding($hasBom)))
}

Update-TextFile (Join-Path $repo 'Directory.Build.props') '(<IrisScriptVersion\b[^>]*>)[^<]*(</IrisScriptVersion>)' "`${1}$version`${2}"
Update-TextFile (Join-Path $destination 'README.md') '(?m)^Source: [^\r\n]*' "Source: NG_Scripter.NET commit $commit ($branch), version $version."

$size = (Get-ChildItem -LiteralPath $destination -File | Where-Object { $_.Extension -in @('.nupkg', '.snupkg') } | Measure-Object Length -Sum).Sum
Write-Host ("{0} packages of {1} in Libs\NGScripter, {2:N1} MB; IrisScriptVersion is set in Directory.Build.props." -f $projects.Count, $version, ($size / 1MB))
