<#
.SYNOPSIS
    Refreshes the in-repo package folder Libs\Nickelony with one version of the Nickelony packages that the suite restores.

.DESCRIPTION
    The suite restores the Nickelony packages (the Toolkit, CodeKit and the language server client) from Libs\Nickelony, a folder feed that
    NuGet.config names, until the packages are published. The script:

    1. Finds the packages that the projects of the repository reference (PackageReference Include="Nickelony.*").
    2. Adds their Nickelony dependencies, read from the .nuspec of each package, until nothing new comes in.
    3. Copies the .nupkg and the .snupkg (symbols) of exactly those packages of the version from the source folder, and removes every other
       file from Libs\Nickelony: older versions and packages the suite no longer uses.
    4. Sets the version in Directory.Build.props (NickelonyVersion), and in Directory.Packages.props when the repository has one.

    Refresh at real milestones, not for every preview pack: each refresh adds the packages to the history of the repository.

.PARAMETER Version
    The version of the packages, such as 1.0.0-preview.83.9.

.PARAMETER Source
    The folder that holds the packed .nupkg and .snupkg files. Default: the artifacts\packages folder of the Toolkit repository beside the
    repository of the suite (..\LanguageServer\artifacts\packages).

.EXAMPLE
    ./Libs/Update-NickelonyPackages.ps1 -Version 1.0.0-preview.83.9

.EXAMPLE
    ./Libs/Update-NickelonyPackages.ps1 -Version 1.0.0-preview.84.0 -Source D:\Toolkit\artifacts\packages
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')]
    [string]$Version,

    [string]$Source
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

Add-Type -AssemblyName System.IO.Compression.FileSystem

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$destination = Join-Path $PSScriptRoot 'Nickelony'

if (-not $Source) { $Source = Join-Path (Split-Path $repo -Parent) 'LanguageServer\artifacts\packages' }

$Source = $PSCmdlet.GetUnresolvedProviderPathFromPSPath($Source)

if (-not (Test-Path $Source -PathType Container)) { throw "The source folder $Source does not exist; pass -Source." }

# Folders whose project files are not the suite's own: build output, packed releases, and the worktrees of other sessions.
$skippedFolders = @('bin', 'obj', 'artifacts', '.claude', '.git', 'node_modules')

function Get-ProjectFiles([string]$folder)
{
    foreach ($item in Get-ChildItem -LiteralPath $folder -Force)
    {
        if ($item.PSIsContainer)
        {
            if ($skippedFolders -notcontains $item.Name) { Get-ProjectFiles $item.FullName }
        }
        elseif ($item.Extension -in @('.csproj', '.props', '.targets'))
        {
            $item
        }
    }
}

function Get-PackageFile([string]$id, [string]$extension)
{
    Join-Path $Source "$id.$Version$extension"
}

# The Nickelony dependencies of a package, from the .nuspec inside the .nupkg.
function Get-NickelonyDependencies([string]$package)
{
    $archive = [System.IO.Compression.ZipFile]::OpenRead($package)

    try
    {
        $entry = $archive.Entries | Where-Object { $_.FullName -notlike '*/*' -and $_.Name -like '*.nuspec' } | Select-Object -First 1

        if ($null -eq $entry) { throw "$package holds no .nuspec." }

        $reader = New-Object System.IO.StreamReader($entry.Open())

        try { [xml]$nuspec = $reader.ReadToEnd() }
        finally { $reader.Dispose() }
    }
    finally
    {
        $archive.Dispose()
    }

    $ids = foreach ($dependency in $nuspec.GetElementsByTagName('dependency'))
    {
        $id = $dependency.GetAttribute('id')
        if ($id -like 'Nickelony.*') { $id }
    }

    @($ids | Sort-Object -Unique)
}

# 1. The direct references of the suite.
$direct = @(Get-ProjectFiles $repo | ForEach-Object {
    [regex]::Matches((Get-Content -Raw -LiteralPath $_.FullName), 'PackageReference\s+Include="(Nickelony\.[^"]+)"') | ForEach-Object { $_.Groups[1].Value }
} | Sort-Object -Unique)

if ($direct.Count -eq 0) { throw 'No project of the repository references a Nickelony package.' }

# 2. Their Nickelony dependencies, to the end of the chain.
$needed = [System.Collections.Generic.SortedSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$queue = [System.Collections.Generic.Queue[string]]::new()

foreach ($id in $direct) { if ($needed.Add($id)) { $queue.Enqueue($id) } }

while ($queue.Count -gt 0)
{
    $id = $queue.Dequeue()
    $package = Get-PackageFile $id '.nupkg'

    if (-not (Test-Path -LiteralPath $package)) { throw "The source folder lacks $id $Version ($package)." }

    foreach ($dependency in Get-NickelonyDependencies $package)
    {
        if ($needed.Add($dependency)) { $queue.Enqueue($dependency) }
    }
}

# 3. Exactly those packages in the folder, and nothing else.
New-Item -ItemType Directory -Force $destination | Out-Null

$kept = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)

foreach ($id in $needed)
{
    foreach ($extension in @('.nupkg', '.snupkg'))
    {
        $file = Get-PackageFile $id $extension

        if (-not (Test-Path -LiteralPath $file))
        {
            if ($extension -eq '.nupkg') { throw "The source folder lacks $file." }

            Write-Warning "$id $Version has no symbol package; it is copied without one."
            continue
        }

        Copy-Item -LiteralPath $file -Destination $destination -Force
        [void]$kept.Add((Split-Path $file -Leaf))
    }
}

foreach ($file in Get-ChildItem -LiteralPath $destination -File)
{
    if ($file.Extension -in @('.nupkg', '.snupkg') -and -not $kept.Contains($file.Name)) { Remove-Item -LiteralPath $file.FullName }
}

# 4. The version that the projects restore.
function Set-VersionInFile([string]$path, [string]$pattern, [string]$replacement)
{
    if (-not (Test-Path -LiteralPath $path)) { return $false }

    $bytes = [System.IO.File]::ReadAllBytes($path)
    $hasBom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $text = [System.IO.File]::ReadAllText($path)
    $updated = [regex]::Replace($text, $pattern, $replacement)

    if ($updated -ceq $text) { return $false }

    [System.IO.File]::WriteAllText($path, $updated, (New-Object System.Text.UTF8Encoding($hasBom)))
    return $true
}

$bumped = @()

if (Set-VersionInFile (Join-Path $repo 'Directory.Build.props') '(<NickelonyVersion\b[^>]*>)[^<]*(</NickelonyVersion>)' "`${1}$Version`${2}")
{
    $bumped += 'Directory.Build.props'
}

if (Set-VersionInFile (Join-Path $repo 'Directory.Packages.props') '(<PackageVersion\s+Include="Nickelony\.[^"]+"\s+Version=")[^"]*(")' "`${1}$Version`${2}")
{
    $bumped += 'Directory.Packages.props'
}

$size = (Get-ChildItem -LiteralPath $destination -File | Measure-Object Length -Sum).Sum
$versionNote = if ($bumped.Count -gt 0) { 'set in ' + ($bumped -join ' and ') } else { 'already set' }

Write-Host ("{0} packages ({1} referenced, {2} as dependencies) of {3} in Libs\Nickelony, {4:N1} MB; the version is {5}." -f `
    $needed.Count, $direct.Count, ($needed.Count - $direct.Count), $Version, ($size / 1MB), $versionNote)
Write-Host 'NuGet keeps one copy of each version in its cache: a package repacked under the same version needs a new version, not a refresh.'
