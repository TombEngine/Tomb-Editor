<#
.SYNOPSIS
    The per-view A/B render: draws every view of the suite from a baseline commit and from this tree, and compares the pictures pixel by pixel.

.DESCRIPTION
    Builds Tools/ViewRender twice (the baseline tree gets the tool of this tree, so both sides draw the same views the same way), runs `render` in each build, and
    runs `compare`. A picture that differs is reported with its changed pixel count and bounding box, and written as one PNG with the baseline, the change and the
    marks side by side. A view whose size changed is reported too, even when its picture is identical, because a view that is drawn at a fixed size can hide a change
    of the size that it asks for.

    Nothing is pushed, stashed or checked out in this tree. The baseline is a detached worktree under the temporary folder, removed at the end, unless -BaselinePath
    names a checkout that already exists.

.PARAMETER Baseline
    The commit to compare with: a hash, a branch or a ref. Ignored when -BaselinePath is given.

.PARAMETER BaselinePath
    A checkout of the baseline that already exists (it gets a copy of Tools/ViewRender, and is built in place).

.PARAMETER Configuration
    Debug (the default) or Release.

.PARAMETER Themes
    The themes to draw, comma separated: Dark, Black, Light, WinRoomEdit.

.PARAMETER States
    none (the default); collapse: every child of a spaced panel is also drawn collapsed, one picture each; collapse-all: the same for every child of every panel that the XAML of a
    view declares (plain panels too), named after the collapsed element, for a change that moves the spacing of siblings from margins to spaced panels; or toggle: every child of any
    panel of the view is also drawn with its visibility flipped (collapsed if it is visible, shown if it is collapsed), named by the child and not by its panel, so that a change of the
    panels does not move the names.

.PARAMETER Filter
    Draw only the views whose full name contains one of these words, comma separated.

.PARAMETER Output
    The folder that receives baseline, changed, diff and report.txt. Defaults to artifacts\viewrender below this tree.

.PARAMETER Determinism
    Instead of comparing with a baseline, draws this tree twice and compares the two renders: they must be identical.

.PARAMETER SkipBuild
    Uses the tool builds that exist.

.PARAMETER Keep
    Keeps the baseline worktree.

.EXAMPLE
    ./Tools/ViewRender/Compare-ViewRender.ps1 -Baseline <baseline-commit>

.EXAMPLE
    ./Tools/ViewRender/Compare-ViewRender.ps1 -Baseline HEAD~1 -Themes Dark,Light -Filter TombIDE.Views,TombIDE.Controls -States collapse

.EXAMPLE
    ./Tools/ViewRender/Compare-ViewRender.ps1 -Determinism
#>
[CmdletBinding()]
param(
    [string]$Baseline = 'HEAD',
    [string]$BaselinePath,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [string]$Themes = 'Dark',
    [ValidateSet('none', 'collapse', 'collapse-all', 'toggle')]
    [string]$States = 'none',
    [string]$Filter,
    [string]$Output,
    [switch]$Determinism,
    [switch]$SkipBuild,
    [switch]$Keep
)

$ErrorActionPreference = 'Stop'

$repo = (git -C $PSScriptRoot rev-parse --show-toplevel).Trim()

if (-not $Output) { $Output = Join-Path $repo 'artifacts\viewrender' }

$Output = [IO.Path]::GetFullPath($Output)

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

function Build-Tool {
    param([string]$Root)

    $project = Join-Path $Root 'Tools\ViewRender\ViewRender.csproj'

    if (-not $SkipBuild) {
        # Out-Host keeps what the build prints out of the value that this function returns.
        Invoke-Native "Build of $project" { dotnet build $project -c $Configuration -p:Platform=x64 -m:2 -nologo -v q | Out-Host }
    }

    $exe = Get-ChildItem (Join-Path $Root 'Tools\ViewRender\bin') -Recurse -Filter 'ViewRender.exe' |
        Where-Object { $_.FullName -like "*$Configuration*" } | Select-Object -First 1

    if (-not $exe) { throw "ViewRender.exe was not found below $Root." }

    return [string]$exe.FullName
}

function Invoke-Render {
    param([string]$Exe, [string]$Folder)

    $arguments = @('render', '--output', $Folder, '--themes', $Themes, '--states', $States)

    if ($Filter) { $arguments += @('--filter', $Filter) }

    Invoke-Native "Render into $Folder" { & $Exe @arguments | Out-Host }
}

$work = $null
$createdWorktree = $false

try {
    $current = Build-Tool -Root $repo

    if ($Determinism) {
        $first = Join-Path $Output 'determinism-1'
        $second = Join-Path $Output 'determinism-2'

        Invoke-Render -Exe $current -Folder $first
        Invoke-Render -Exe $current -Folder $second

        # The side-by-side pictures of an earlier run would look like this run's.
        if (Test-Path (Join-Path $Output 'determinism-diff')) { Remove-Item (Join-Path $Output 'determinism-diff') -Recurse -Force }

        & $current compare $first $second --diff (Join-Path $Output 'determinism-diff') --report (Join-Path $Output 'determinism-report.txt')

        exit $LASTEXITCODE
    }

    if ($BaselinePath) {
        $work = [IO.Path]::GetFullPath($BaselinePath)
    }
    else {
        $sha = (git -C $repo rev-parse --verify "$Baseline^{commit}").Trim()
        $work = Join-Path ([IO.Path]::GetTempPath()) ('vr-' + $sha.Substring(0, 9))

        if (Test-Path $work) { Invoke-Native 'git worktree remove' { git -C $repo worktree remove --force $work } }

        Invoke-Native 'git worktree add' { git -C $repo worktree add --detach $work $sha }
        $createdWorktree = $true
    }

    Write-Host "Baseline in $work"

    # The tool of this tree runs on both sides; only the libraries that it draws with differ.
    $target = Join-Path $work 'Tools\ViewRender'
    New-Item -ItemType Directory -Force $target | Out-Null
    Invoke-Native 'Copy of the tool' { robocopy (Join-Path $repo 'Tools\ViewRender') $target /MIR /XD bin obj /NFL /NDL /NJH /NJS /NP | Out-Null; if ($LASTEXITCODE -lt 8) { $global:LASTEXITCODE = 0 } }

    $baselineExe = Build-Tool -Root $work

    $baselineImages = Join-Path $Output 'baseline'
    $changedImages = Join-Path $Output 'changed'

    Invoke-Render -Exe $baselineExe -Folder $baselineImages
    Invoke-Render -Exe $current -Folder $changedImages

    if (Test-Path (Join-Path $Output 'diff')) { Remove-Item (Join-Path $Output 'diff') -Recurse -Force }

    & $current compare $baselineImages $changedImages --diff (Join-Path $Output 'diff') --report (Join-Path $Output 'report.txt')

    exit $LASTEXITCODE
}
finally {
    if ($createdWorktree -and -not $Keep -and (Test-Path $work)) {
        Invoke-Native 'git worktree remove' { git -C $repo worktree remove --force $work }
    }
}
