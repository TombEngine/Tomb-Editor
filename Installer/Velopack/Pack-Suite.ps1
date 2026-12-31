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

.PARAMETER CheckStageOnly
    Checks the staging folder that is in WorkDir already (the list of required files and the OCX helper) and does nothing else: no publish, no staging, no vpk.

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

    [switch]$SkipPack,

    [switch]$CheckStageOnly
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
    'TombIDE\TombIDE\TombIDE.csproj',
    'TombIDE\TombIDE.REGSVR\TombIDE.REGSVR.csproj'
)

# The executables that ship, by name.
$executables = @(
    'TombEditor.exe',
    'WadTool.exe',
    'SoundTool.exe',
    'TombIDE.exe',
    'TombIDE Library Registration.exe'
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
$dataFolders = @('Assets', 'Catalogs', 'Configs', 'Extensions', 'Licenses', 'Rendering', 'Resources', 'TIDE', 'runtimes')

# The list of the components of other authors and the texts of their licenses: every file of the source ships, whatever its name.
$licensesFolder = 'Licenses'
$licensesSource = 'TombLib\TombLib.WPF\Licenses'

# What never ships, wherever it is but in the folder of the licenses.
$excludedFilePatterns = @('*.pdb', '*.prj2', '*.prj', '*Log.txt', '*.log', '*.vshost.*', '*.tmp')

# Of the runtime folders, only those of the package: the native files of win-x64 and the managed Windows assemblies of win.
$keptRuntimes = @('win', 'win-x64')

# Files and folders that must be in the package, or a tool does not start or loses a feature, each with the code that reads it. A missing one fails the script (also with -SkipPack), so a
# change to how the data is published cannot ship a package that starts and cannot, for example, give a Lua project its language server. Paths are relative to the program folder, which
# is AppContext.BaseDirectory of every tool.
$required = [ordered]@{
    # The executables and the update library.
    'TombEditor.exe'                 = 'the main executable of the package ($mainExe)'
    'WadTool.exe'                    = 'started by Tomb Editor and TombIDE (SuiteApp)'
    'SoundTool.exe'                  = 'started by Tomb Editor and TombIDE (SuiteApp)'
    'TombIDE.exe'                    = 'the WPF TombIDE (SuiteApp.TombIDE)'
    'TombLib.Rendering.dll'          = 'the shared viewport renderer'
    'TombLib.Rendering.Graphics.dll' = 'the rendering interfaces and shader loader'
    'TombLib.Rendering.Graphics.Vulkan.dll' = 'the default backend and its SPIR-V shaders'
    'TombLib.Updates.dll'            = 'the update check and the install hooks of every tool (SuiteStartup)'
    'Velopack.dll'                   = 'VelopackApp.Run, called in the Main of every executable'
    # The OCX helper: TombLib.Scripting.IrisScript NGCompiler.AreLibrariesRegistered runs "TombIDE Library Registration.exe" (IrisScriptCompilerPaths.LibraryRegistrationExecutable) when the
    # system lacks the OCX files that NG Center needs. The exe is an apphost; the program and the OCX files, which are embedded in it (TombIDE.REGSVR.csproj, COM\*.ocx), are in the dll beside
    # it, which is checked below by size.
    'TombIDE Library Registration.exe' = 'run by NGCompiler.AreLibrariesRegistered when the OCX files of NG Center are not registered'
    'TombIDE Library Registration.dll' = 'the program of the helper, with the four OCX files embedded'
    # Data folders of the suite.
    'Catalogs\Engines'               = 'the engine catalogs of Tomb Editor (TombLib catalogs)'
    'Resources\te_file.ico'          = 'the file type icon of .prj2 (SuiteShellIntegration)'
    'Resources\wt_file.ico'          = 'the file type icon of .wad2 (SuiteShellIntegration)'
    'Resources\tide_file.ico'        = 'the file type icon of .trproj (SuiteShellIntegration)'
    'Resources\Localization'         = 'the language files (TombLib.WPF localization)'
    'Resources\Themes'               = 'the color themes (TombLib.Theming.Wpf)'
    'Extensions\TombEditor.TriggerLinks\extension.json'           = 'the description of the extension for the links of triggers (SuiteUserData.SuppliedExtensionsFolder)'
    'Extensions\TombEditor.TriggerLinks\TombEditor.TriggerLinks.dll' = 'the extension for the links of triggers'
    'Extensions\TombEditor.TriggerLinks\Icons\links.png'          = 'the icon of its command'
    'Extensions\TombEditor.TriggerLinks\Texts\en.json'            = 'its texts'
    'Licenses\components.json'       = 'the components of other authors, for the About window of every tool (TombLib.WPF Dialogs\Licenses); Assert-StageComplete checks the texts beside it'
    'Assets\Wads'                    = 'the wads of a new Tomb Engine project (IdeResources.AssetsDirectory)'
    # The scripting providers. The language configuration and the TextMate grammar of each language: IScriptLanguage assets, ScriptResourceArea.Configs (GameFlowLanguage.cs, IrisScriptLanguage.cs,
    # LuaLanguage.cs, TrxLanguage.cs).
    'Configs\Languages\GameFlow\gameflow.tmLanguage.json'      = 'GameFlowLanguage.cs: the TextMate grammar of GameFlow'
    'Configs\Languages\GameFlow\language-configuration.json'   = 'GameFlowLanguage.cs: the language configuration of GameFlow'
    'Configs\Languages\IrisScript\irisscript.tmLanguage.json'  = 'IrisScriptLanguage.cs: the TextMate grammar of IrisScript'
    'Configs\Languages\IrisScript\language-configuration.json' = 'IrisScriptLanguage.cs: the language configuration of IrisScript'
    'Configs\Languages\Lua\lua.tmLanguage.json'                = 'LuaLanguage.cs: the TextMate grammar of Lua'
    'Configs\Languages\Lua\language-configuration.json'        = 'LuaLanguage.cs: the language configuration of Lua'
    'Configs\Languages\TRX\trx.tmLanguage.json'                = 'TrxLanguage.cs: the TextMate grammar of the TRX game flow'
    'Configs\Languages\TRX\language-configuration.json'        = 'TrxLanguage.cs: the language configuration of the TRX game flow'
    'Resources\GameFlow\GameFlowDefinitions.json'              = 'GameFlowDefinitionCatalog.cs: ScriptResourceLocator (ScriptResourceArea.Resources) + GameFlow\GameFlowDefinitions.json'
    'Resources\TRX\gameflow.schema.json'                       = 'TrxResourcePaths.GetGameFlowSchemaPath'
    'scripter_constants.txt'         = 'NgScripterOptionsBuilder.ConstantsFileName, read from the program folder by the IrisScript language service'
    # The TIDE folder (it ships from TombIDE, TombIDE.csproj).
    'TIDE\LuaLS\bin\lua-language-server.exe' = 'LuaServerSetup.GetExecutablePath: ScriptResourceLocator (ScriptResourceArea.Tide) + LuaLS\bin\lua-language-server.exe; without it a Lua project has no IntelliSense'
    'TIDE\LuaLS\main.lua'           = 'the entry script of the Lua language server, which lua-language-server.exe loads'
    'TIDE\Templates\Shared\PLAY.exe'  = 'IdeResources.LauncherFile: the launcher that every new project gets'
    'TIDE\Templates\Shared\splash.xml' = 'IdeResources.SplashSettingsFile'
    'TIDE\Templates\Presets\TEN.zip'  = 'BuiltInEngines (Tomb Engine): IdeResources.PresetsDirectory'
    'TIDE\Templates\Presets\TRNG.zip' = 'BuiltInEngines (TRNG): IdeResources.PresetsDirectory'
    'TIDE\Templates\Presets\TR4.zip'  = 'BuiltInEngines (TRLE): IdeResources.PresetsDirectory'
    'TIDE\Templates\Presets\TR1.zip'  = 'BuiltInEngines (TR1X): IdeResources.PresetsDirectory'
    'TIDE\Templates\Presets\TR2X.zip' = 'BuiltInEngines (TR2X): IdeResources.PresetsDirectory'
    'TIDE\Templates\Presets\TR3X.zip' = 'BuiltInEngines (TR3X): IdeResources.PresetsDirectory'
    'TIDE\Templates\Defaults'       = 'BuiltInEngines: the launcher icons (LauncherIcon, Defaults\Game Icons)'
    'TIDE\TEN\API.xml'              = 'IdeResources.TenApiDirectory: the description of the Tomb Engine API that the stubs are made from'
    'TIDE\NGC\NG_Center.exe'        = 'IrisScriptCompilerPaths.NGCExecutable'
    'TIDE\NGC\center_settings.bin'  = 'NgCenterSetup: the settings file that holds the path of the virtual game engine'
    'TIDE\NGC\VGE\Objects.h'       = 'ObjectsHeader.GetStockPath: the stock header of a TRNG project (IrisScriptCompilerPaths.VGEDirectory)'
    'TIDE\NGC\VGE\Script'          = 'IrisScriptCompilerPaths.VGEScriptDirectory: the folder that NGCompiler copies the script into'
    'TIDE\GFL\gameflow.exe'         = 'GameFlowScript ScriptCompiler: the TR2 compiler (GameFlowCompilerPaths.GameFlow2Directory)'
    'TIDE\GF3\TRGameflow.exe'       = 'GameFlowScript ScriptCompiler: the TR3 compiler (GameFlowCompilerPaths.GameFlow3Directory)'
}

if ($env:VulkanOnly -ne 'true')
{
    $required['TombLib.Rendering.Graphics.DX11.dll'] = 'the Direct3D backend and its compiled shaders'
    $required['TombLib.Rendering.Graphics.OpenGL.dll'] = 'the OpenGL backend and its GLSL shaders'
}

# Reject stale binaries left by older builds.
$forbidden = @('File Association.exe', 'd3dcompiler_43.dll', 'SharpDX*.dll')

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

function Assert-StageComplete([string]$stageDir)
{
    foreach ($path in $required.Keys)
    {
        if (-not (Test-Path (Join-Path $stageDir $path))) { throw "The staging folder lacks $path ($($required[$path]))." }
    }

    foreach ($file in Get-ChildItem (Join-Path $repo $licensesSource) -File)
    {
        $staged = Join-Path $stageDir "$licensesFolder\$($file.Name)"

        if (-not (Test-Path $staged)) { throw "The staging folder lacks $licensesFolder\$($file.Name), which lies in $licensesSource." }
        if ((Get-Item $staged).Length -ne $file.Length) { throw "$licensesFolder\$($file.Name) in the staging folder is not the file in $licensesSource." }
    }

    # The OCX helper carries the four OCX files as resources of its dll, so a helper that lost them is smaller than they are together.
    $ocxBytes = (Get-ChildItem (Join-Path $repo 'TombIDE\TombIDE.REGSVR\COM') -Filter '*.ocx' | Measure-Object Length -Sum).Sum
    $helperBytes = (Get-Item (Join-Path $stageDir 'TombIDE Library Registration.dll')).Length
    if ($helperBytes -lt $ocxBytes) { throw "TombIDE Library Registration.dll ($helperBytes bytes) is smaller than the OCX files that it embeds ($ocxBytes bytes), so they are not in it." }

    foreach ($name in $forbidden)
    {
        if (@(Get-ChildItem $stageDir -Recurse -Filter $name).Count -gt 0) { throw "$name must never ship." }
    }
}

# Checks a staging folder that is already there, without publishing: for a change of the lists above, and to see the failure of a missing file.
if ($CheckStageOnly)
{
    Assert-StageComplete $stageDir
    Write-Host "The staging folder $stageDir has everything that is required."
    return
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

    if ($forbidden | Where-Object { $file.Name -like $_ }) { throw "$($file.Name) is in the publish but must never ship." }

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
            if ($folder.Name -ne $licensesFolder -and (Test-Excluded $file.Name)) { continue }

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

Assert-StageComplete $stageDir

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

# What Setup installs when it is missing. The C++ runtime serves native files of the package: assimp.dll and DirectXTexNetImpl.dll need the
# x64 one, and the TR3 script compiler (TIDE\GF3\TRGameflow.exe) the x86 one.
$framework = 'net10-x64-desktop,vcredist144-x64,vcredist144-x86'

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
    '--framework', $framework,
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
