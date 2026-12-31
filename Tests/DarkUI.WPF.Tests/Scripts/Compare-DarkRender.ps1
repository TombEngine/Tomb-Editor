<#
.SYNOPSIS
    The Dark A/B render of DarkUI.WPF: draws the gallery from a baseline commit and from this tree, and compares the two images byte by byte.

.DESCRIPTION
    Text rendering differs between machines, so the gallery (every primitive in every state, with text) is never a committed golden. This
    script draws it twice on this machine: once with the DarkUI.WPF of a baseline commit (built in a temporary git worktree) and once with
    the DarkUI.WPF of this working tree. The gallery code is the same on both sides: Tools/DarkUiAbRender links it from
    Tests/DarkUI.WPF.Tests/Infrastructure, and this script copies those two folders from this tree into the baseline worktree before it
    builds there. The two PNG files must be byte-identical. A difference means that the change moved a pixel of Dark, which is only allowed
    when the look of Dark is changed on purpose.

    Nothing is pushed, stashed or checked out in this tree: the worktree is detached and removed at the end.

.PARAMETER Baseline
    The commit to compare with: a hash, a branch or a ref such as origin/master. Use HEAD to compare this working tree with its last commit,
    and the commit that holds the look to keep to compare with that.

.PARAMETER Configuration
    Debug or Release.

.PARAMETER Themes
    The themes to draw, comma separated. Dark is the theme that must not change, and it is the default.

.PARAMETER Keep
    Keeps the baseline worktree and the images instead of removing the worktree.

.EXAMPLE
    ./Tests/DarkUI.WPF.Tests/Scripts/Compare-DarkRender.ps1 -Baseline HEAD

.EXAMPLE
    ./Tests/DarkUI.WPF.Tests/Scripts/Compare-DarkRender.ps1 -Baseline origin/master -Configuration Release
#>
[CmdletBinding()]
param(
    [string]$Baseline = 'HEAD',
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [string]$Themes = 'Dark',
    [switch]$Keep
)

$ErrorActionPreference = 'Stop'

$repo = (git -C $PSScriptRoot rev-parse --show-toplevel).Trim()
$sha = (git -C $repo rev-parse --verify "$Baseline^{commit}").Trim()
$work = Join-Path ([IO.Path]::GetTempPath()) ('darkui-ab-' + $sha.Substring(0, 9))
$images = Join-Path $repo 'artifacts\ab'
$baselineImages = Join-Path $images 'baseline'
$currentImages = Join-Path $images 'current'

Write-Host "Baseline $Baseline ($($sha.Substring(0, 9))) in $work"

function Invoke-Native {
    param([string]$Description, [scriptblock]$Command)

    # Windows PowerShell 5.1 turns what a native command writes to stderr (git prints its progress there) into errors that stop the script.
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'

    try {
        & $Command
    }
    finally {
        $ErrorActionPreference = $previous
    }

    if ($LASTEXITCODE -ne 0) { throw "$Description failed with exit code $LASTEXITCODE." }
}

function Build-AndRender {
    param([string]$Root, [string]$Output)

    $project = Join-Path $Root 'Tools\DarkUiAbRender\DarkUiAbRender.csproj'

    Invoke-Native "Build of $project" { dotnet build $project -c $Configuration -p:Platform=x64 -nologo -v q }

    $exe = Get-ChildItem (Join-Path $Root 'Tools\DarkUiAbRender\bin') -Recurse -Filter 'DarkUiAbRender.exe' |
        Where-Object { $_.FullName -like "*$Configuration*" } | Select-Object -First 1

    if (-not $exe) { throw "DarkUiAbRender.exe was not found below $Root." }

    if (Test-Path $Output) { Remove-Item $Output -Recurse -Force }
    Invoke-Native "Render in $Root" { & $exe.FullName --output $Output --themes $Themes }
}

try {
    if (Test-Path $work) {
        Invoke-Native "git worktree remove" { git -C $repo worktree remove --force $work }
    }

    Invoke-Native 'git worktree add' { git -C $repo worktree add --detach $work $sha }

    # The gallery code of this tree runs on both sides; only DarkUI.WPF differs.
    foreach ($folder in 'Tools\DarkUiAbRender', 'Tests\DarkUI.WPF.Tests\Infrastructure') {
        $target = Join-Path $work $folder
        New-Item -ItemType Directory -Force $target | Out-Null
        Invoke-Native "Copy of $folder" { robocopy (Join-Path $repo $folder) $target /MIR /XD bin obj /NFL /NDL /NJH /NJS /NP | Out-Null; if ($LASTEXITCODE -lt 8) { $global:LASTEXITCODE = 0 } }
    }

    Build-AndRender -Root $work -Output $baselineImages
    Build-AndRender -Root $repo -Output $currentImages
}
finally {
    if (-not $Keep -and (Test-Path $work)) {
        Invoke-Native "git worktree remove" { git -C $repo worktree remove --force $work }
    }
}

$different = @()

foreach ($file in Get-ChildItem $baselineImages -Filter '*.png') {
    $other = Join-Path $currentImages $file.Name

    if (-not (Test-Path $other)) {
        $different += "$($file.Name): not drawn by this tree"
    }
    elseif ((Get-FileHash $file.FullName).Hash -ne (Get-FileHash $other).Hash) {
        $different += "$($file.Name): the images differ ($($file.FullName) and $other)"
    }
    else {
        Write-Host "$($file.Name): identical ($((Get-Item $other).Length) bytes)"
    }
}

if ($different.Count -gt 0) {
    $different | ForEach-Object { Write-Error $_ -ErrorAction Continue }
    Write-Host 'The change moved pixels of the gallery: compare the two images. A difference is only allowed when the look of the theme was changed on purpose.'
    exit 1
}

Write-Host 'The Dark A/B render is byte-identical.'
