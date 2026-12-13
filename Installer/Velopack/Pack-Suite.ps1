<#
.SYNOPSIS
    Publishes the Tomb Editor suite into a clean staging folder from an allowlist, and packs it as one Velopack release.

.DESCRIPTION
    The package never comes from the shared build folder (BuildRelease), which keeps whatever earlier builds left there. Instead:

    1. The shipped executables are published (framework-dependent, x64) into a fresh folder: TombEditor (the main executable), WadTool,
       SoundTool, the WPF TombIDE and the OCX registration helper of TombIDE.
    2. Only what the allowlist names is copied from there into a fresh staging folder: the executables by name, the assemblies and their
       runtime files, the satellite resource folders, and the data folders. Anything else at the top of the publish fails the script, so a
       new file is added to the allowlist on purpose. Symbols, logs, levels and folders of older target frameworks never ship.
    3. vpk packs the staging folder as the release <Version> of the channel. When the output folder already holds the releases of earlier
       versions of the channel, vpk adds the delta packages from the latest one.

    Nothing is uploaded: release.yml publishes the releases of master, and a release from anywhere else is published by hand (see
    VELOPACK.md beside this script).

.PARAMETER Version
    The version of the release, three numbers (2.1.7). Every release of a channel must be newer than the one before.

.PARAMETER Channel
    stable or nightly.

.PARAMETER OutputDir
    The folder of the releases of the channel; it keeps the earlier releases that the deltas are made from.
    Default: artifacts\velopack\releases\<channel> below the repository.

.PARAMETER WorkDir
    The folder of the publish and of the staging folder, emptied first. Default: artifacts\velopack\work below the repository.

.PARAMETER ReleaseNotes
    A Markdown file of release notes, or nothing.

.PARAMETER SourceRevisionId
    The commit, which the product version of every assembly then names (2.1.7+abc1234), as in the builds of CI.

.PARAMETER SkipPack
    Stages only, without vpk.

.EXAMPLE
    ./Installer/Velopack/Pack-Suite.ps1 -Version 2.1.7 -Channel stable
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,

    [ValidateSet('stable', 'nightly')]
    [string]$Channel = 'stable',

    [string]$OutputDir,

    [string]$WorkDir,

    [string]$ReleaseNotes,

    [ValidatePattern('^[0-9a-fA-F]{0,40}$')]
    [string]$SourceRevisionId,

    [switch]$SkipPack
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path

if (-not $OutputDir) { $OutputDir = Join-Path $repo "artifacts\velopack\releases\$Channel" }
if (-not $WorkDir) { $WorkDir = Join-Path $repo 'artifacts\velopack\work' }

# A relative folder is taken from the current location, not from the folder of the process or of the repository.
$OutputDir = $PSCmdlet.GetUnresolvedProviderPathFromPSPath($OutputDir)
$WorkDir = $PSCmdlet.GetUnresolvedProviderPathFromPSPath($WorkDir)

$publishDir = Join-Path $WorkDir 'publish'
$stageDir = Join-Path $WorkDir 'stage'

# The package: one id for the whole suite. It is not "TombEditor", because the NSIS uninstaller of older releases deletes
# %LocalAppData%\TombEditor, which is where Velopack would install a package of that id.
$packId = 'TombEngine.TombEditor'
$mainExe = 'TombEditor.exe'

# The projects whose publish makes the package.
$projects = @(
    'TombEditor\TombEditor.csproj',
    'WadTool\WadTool.csproj',
    'SoundTool\SoundTool.csproj',
    'TombIDE\TombIDE.Wpf\TombIDE.Wpf.csproj',
    'TombIDE\TombIDE.REGSVR\TombIDE.REGSVR.csproj'
)

# The executables that ship, by name. The WinForms TombIDE.exe and the File Association tool are not among them.
$executables = @(
    'TombEditor.exe',
    'WadTool.exe',
    'SoundTool.exe',
    'TombIDE.Wpf.exe',
    'TombIDE Library Registration.exe',
    'd3dcompiler_43.dll'
)

# The other files at the top of the folder, by pattern: assemblies and what the runtime reads beside them.
$topFilePatterns = @(
    '*.dll',
    '*.deps.json',
    '*.runtimeconfig.json',
    '*.dll.config',
    'scripter_constants.txt'
)

# The data folders, copied whole (after the exclusions below).
$dataFolders = @('Assets', 'Catalogs', 'Configs', 'Rendering', 'Resources', 'TIDE', 'runtimes')

# What never ships, wherever it is.
$excludedFilePatterns = @('*.pdb', '*.prj2', '*.prj', '*Log.txt', '*.log', '*.vshost.*', '*.tmp')

# Of the runtime folders, only those of the package: the native files of win-x64 and the managed Windows assemblies of win.
$keptRuntimes = @('win', 'win-x64')

# Files that must be in the package, or the tools do not start or lose a feature.
$required = @(
    'TombEditor.exe', 'WadTool.exe', 'SoundTool.exe', 'TombIDE.Wpf.exe', 'TombIDE Library Registration.exe', 'd3dcompiler_43.dll',
    'TombLib.Updates.dll', 'Velopack.dll',
    'Catalogs\Engines', 'Configs\Languages', 'Resources\te_file.ico', 'Resources\wt_file.ico', 'Resources\tide_file.ico',
    'Resources\Localization', 'Resources\Themes', 'Assets\Wads', 'TIDE\Templates'
)

# Files that must never be in the package.
$forbidden = @('TombIDE.exe', 'File Association.exe')

function Reset-Folder([string]$path)
{
    if (Test-Path $path) { Remove-Item -Recurse -Force $path }
    New-Item -ItemType Directory -Force $path | Out-Null
}

function Test-Excluded([string]$name)
{
    foreach ($pattern in $excludedFilePatterns)
    {
        if ($name -like $pattern) { return $true }
    }

    return $false
}

function Test-KeptRuntime([string]$relative)
{
    foreach ($runtime in $keptRuntimes)
    {
        if ($relative.StartsWith("runtimes\$runtime\", [StringComparison]::OrdinalIgnoreCase)) { return $true }
    }

    return $false
}

# The projects publish into one folder, so two versions of one package would leave the files of the last publish under the deps.json of the
# others: that fails here rather than at run time.
function Assert-OneVersionPerPackage([string]$folder)
{
    $versions = @{}

    foreach ($deps in Get-ChildItem $folder -Filter '*.deps.json' -File)
    {
        $libraries = (Get-Content -Raw $deps.FullName | ConvertFrom-Json).libraries

        foreach ($library in $libraries.PSObject.Properties)
        {
            if ($library.Value.type -ne 'package') { continue }

            $name, $packageVersion = $library.Name -split '/', 2

            if (-not $versions.ContainsKey($name)) { $versions[$name] = @{} }

            $versions[$name][$packageVersion] = $deps.Name
        }
    }

    $conflicts = @($versions.GetEnumerator() | Where-Object { $_.Value.Count -gt 1 } | ForEach-Object {
        $_.Key + ': ' + (($_.Value.GetEnumerator() | ForEach-Object { $_.Key + ' (' + $_.Value + ')' }) -join ', ')
    })

    if ($conflicts.Count -gt 0) { throw "The shipped projects use different versions of one package:`n  " + ($conflicts -join "`n  ") }
}

function Test-CultureFolder([System.IO.DirectoryInfo]$folder)
{
    if ($folder.Name -cnotmatch '^[a-z]{2,3}(-[A-Za-z]{2,4})*$') { return $false }

    $files = @(Get-ChildItem $folder.FullName -Recurse -File)

    return $files.Count -gt 0 -and @($files | Where-Object { $_.Name -notlike '*.resources.dll' }).Count -eq 0
}

Write-Host "Publishing the suite $Version ($Channel)..."
Reset-Folder $publishDir

foreach ($project in $projects)
{
    # One build at a time, on two nodes, as the machine rules ask.
    & dotnet publish (Join-Path $repo $project) -c Release -p:Platform=x64 --no-self-contained -o $publishDir -m:2 -nologo -v:q -clp:ErrorsOnly `
        "-p:Version=$Version" -p:DebugType=none -p:PublishDocumentationFile=false -p:PublishReferencesDocumentationFiles=false `
        "-p:SourceRevisionId=$SourceRevisionId"
    if ($LASTEXITCODE -ne 0) { throw "The publish of $project failed." }
}

Assert-OneVersionPerPackage $publishDir

Write-Host 'Staging from the allowlist...'
Reset-Folder $stageDir

$unexpected = [System.Collections.Generic.List[string]]::new()

foreach ($file in Get-ChildItem $publishDir -File)
{
    $allowed = $executables -contains $file.Name -or @($topFilePatterns | Where-Object { $file.Name -like $_ }).Count -gt 0

    if ($forbidden -contains $file.Name) { throw "$($file.Name) is in the publish but must never ship." }

    if (Test-Excluded $file.Name) { continue }

    if ($file.Extension -eq '.exe' -and $executables -notcontains $file.Name) { $allowed = $false }

    if ($allowed) { Copy-Item $file.FullName $stageDir }
    else { $unexpected.Add($file.Name) }
}

foreach ($folder in Get-ChildItem $publishDir -Directory)
{
    if ($dataFolders -contains $folder.Name)
    {
        foreach ($file in Get-ChildItem $folder.FullName -Recurse -File)
        {
            if (Test-Excluded $file.Name) { continue }

            $relative = $file.FullName.Substring($publishDir.Length + 1)

            if ($folder.Name -eq 'runtimes' -and -not (Test-KeptRuntime $relative)) { continue }

            $target = Join-Path $stageDir $relative
            New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
            Copy-Item $file.FullName $target
        }
    }
    elseif (Test-CultureFolder $folder)
    {
        Copy-Item $folder.FullName (Join-Path $stageDir $folder.Name) -Recurse
    }
    else
    {
        $unexpected.Add($folder.Name + '\')
    }
}

if ($unexpected.Count -gt 0)
{
    throw "The publish holds what the allowlist does not name; add it to Pack-Suite.ps1 on purpose or stop shipping it:`n  " + ($unexpected -join "`n  ")
}

foreach ($path in $required)
{
    if (-not (Test-Path (Join-Path $stageDir $path))) { throw "The staging folder lacks $path." }
}

foreach ($name in $forbidden)
{
    if (@(Get-ChildItem $stageDir -Recurse -Filter $name).Count -gt 0) { throw "$name must never ship." }
}

# A runtimes\<rid>\lib\<framework> folder is how a package ships per platform; any other framework folder is left over from an older build.
$stale = @(Get-ChildItem $stageDir -Recurse -Directory | Where-Object { $_.Name -like 'net*.0*' -and $_.Parent.Name -ne 'lib' })
if ($stale.Count -gt 0) { throw "The staging folder holds folders of other target frameworks: $($stale.FullName -join ', ')" }

# The list of what ships, for the review of a release.
$manifest = Join-Path $WorkDir "stage-$Version.txt"
Get-ChildItem $stageDir -Recurse -File | ForEach-Object { $_.FullName.Substring($stageDir.Length + 1) } | Sort-Object | Set-Content -Encoding utf8 $manifest

$size = (Get-ChildItem $stageDir -Recurse -File | Measure-Object Length -Sum).Sum
Write-Host ("Staged {0:N0} files, {1:N1} MB; the list is in {2}" -f @(Get-Content $manifest).Count, ($size / 1MB), $manifest)

if ($SkipPack) { return }

New-Item -ItemType Directory -Force $OutputDir | Out-Null

$packArguments = @(
    'pack',
    '--packId', $packId,
    '--packVersion', $Version,
    '--packDir', $stageDir,
    '--mainExe', $mainExe,
    '--packTitle', 'Tomb Editor',
    '--packAuthors', 'Tomb Engine Team',
    '--channel', $Channel,
    '--runtime', 'win-x64',
    '--framework', 'net10-x64-desktop',
    '--icon', (Join-Path $repo 'TombEditor\TE.ico'),
    '--shortcuts', 'Desktop,StartMenuRoot',
    '--outputDir', $OutputDir
)

if ($ReleaseNotes) { $packArguments += @('--releaseNotes', (Resolve-Path $ReleaseNotes).Path) }

Write-Host "Packing with vpk into $OutputDir..."
Push-Location $repo
try
{
    & dotnet tool restore | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'The vpk tool could not be restored (dotnet tool restore).' }

    & dotnet vpk @packArguments
    if ($LASTEXITCODE -ne 0) { throw 'vpk pack failed.' }
}
finally
{
    Pop-Location
}

Get-ChildItem $OutputDir -File | Where-Object { $_.Name -like "*$Version*" -or $_.Name -like 'releases.*' -or $_.Name -like '*Setup*' } |
    ForEach-Object { Write-Host ("  {0,-60} {1,10:N1} MB" -f $_.Name, ($_.Length / 1MB)) }
