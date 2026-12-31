$ErrorActionPreference = 'Stop'
$sha = '862415d51eddc9eac93f462dbc522ffbf929cd52'
$root = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
$archive = "$root.zip"
Invoke-WebRequest -UseBasicParsing "https://codeload.github.com/icsharpcode/AvalonEdit/zip/$sha" -OutFile $archive
if ((Get-FileHash $archive).Hash -ne '6A3C0854D288BFA6518F68773A815067085E0252C5E06FA677FF1FD38EB773AE') {
    throw 'Unexpected AvalonEdit source archive.'
}

Expand-Archive $archive $root
$source = Join-Path $root "AvalonEdit-$sha/ICSharpCode.AvalonEdit"
function Update-AvalonSource($file, $before, $after) {
    $path = Join-Path $source $file
    $content = [IO.File]::ReadAllText($path)
    if (!$content.Contains($before)) {
        throw "Unexpected source in $file"
    }

    [IO.File]::WriteAllText($path, $content.Replace($before, $after))
}

$project = 'ICSharpCode.AvalonEdit.csproj'
Update-AvalonSource $project '<UseWindowsForms>true</UseWindowsForms>' ''
Update-AvalonSource $project '<Reference Include="System.Windows.Forms" />' ''
Update-AvalonSource $project 'net6.0-windows;net8.0-windows;net462' 'net10.0-windows'
Update-AvalonSource $project '<PackageLicenseExpression>MIT</PackageLicenseExpression>' '<PackageLicenseFile>LICENSE</PackageLicenseFile>'
Update-AvalonSource $project '<None Include="docs\PackageReadme.md"' '<None Include="..\LICENSE" Pack="true" PackagePath="/" /><None Include="docs\PackageReadme.md"'
Update-AvalonSource 'CodeCompletion/InsightWindow.cs' 'System.Windows.Forms.Screen.FromPoint(pointOnScreen.ToSystemDrawing()).WorkingArea' 'NativeDisplay.WorkArea(pointOnScreen.ToSystemDrawing())'
Update-AvalonSource 'CodeCompletion/CompletionWindowBase.cs' 'System.Windows.Forms.Screen.GetWorkingArea' 'NativeDisplay.WorkArea'
Update-AvalonSource 'Editing/TextArea.cs' 'System.Windows.Forms.Cursor.Show()' 'NativeDisplay.ShowCursor(true)'
Update-AvalonSource 'Editing/TextArea.cs' 'System.Windows.Forms.Cursor.Hide()' 'NativeDisplay.ShowCursor(false)'

@'
using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ICSharpCode.AvalonEdit;

internal static class NativeDisplay
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public int Left, Top, Right, Bottom;
        public int WorkLeft, WorkTop, WorkRight, WorkBottom;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    internal static extern int ShowCursor(bool visible);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Point point, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    internal static Rectangle WorkArea(Point point)
    {
        const uint MonitorDefaultToNearest = 2;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };

        if (GetMonitorInfo(MonitorFromPoint(point, MonitorDefaultToNearest), ref info))
            return Rectangle.FromLTRB(info.WorkLeft, info.WorkTop, info.WorkRight, info.WorkBottom);

        return new Rectangle(point, Size.Empty);
    }
}
'@ | Set-Content (Join-Path $source 'NativeDisplay.cs') -Encoding ascii

$projectPath = Join-Path $source $project
[xml]$xml = Get-Content $projectPath -Raw
$link = $xml.SelectSingleNode('//PackageReference[@Include="Microsoft.SourceLink.GitHub"]')
$link.ParentNode.RemoveChild($link) | Out-Null
$xml.Save($projectPath)

dotnet pack (Join-Path $source $project) -c Release -p:PackageVersion=6.3.1.121-te.2 -p:AssemblyVersion=6.3.1.120 -p:FileVersion=6.3.1.120 -p:IncludeSymbols=false -o $PSScriptRoot
if ($LASTEXITCODE -ne 0) {
    throw "AvalonEdit pack failed in $source"
}
