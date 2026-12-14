using System.Collections.Generic;

namespace TombIDE.Core.Settings.LegacyImport;

/// <summary>
/// The settings of the old TombIDE (<c>TombIDEConfiguration.xml</c>) that the new IDE has a place for. A field that the file does not have keeps the value that the old IDE
/// would have used.
/// </summary>
public sealed record LegacyTombIdeConfiguration
{
	/// <summary>The width of the main window of the old IDE before the user changed it.</summary>
	public const int DefaultWindowWidth = 1070;

	/// <summary>The height of the main window of the old IDE before the user changed it.</summary>
	public const int DefaultWindowHeight = 640;

	/// <summary>The programs that the old sidebar pinned, in order.</summary>
	public IReadOnlyList<string> PinnedProgramPaths { get; init; } = [];

	/// <summary>The path of Visual Studio Code that the old IDE found, or <see langword="null"/>.</summary>
	public string? VsCodePath { get; init; }

	/// <summary>Whether the user chose not to be asked to install the Lua extension again.</summary>
	public bool DoNotAskToInstallLuaExtension { get; init; }

	/// <summary>Whether the previews of the Game page used the 4:3 shape.</summary>
	public bool StandardAspectRatioPreviewEnabled { get; init; }

	/// <summary>The project that the start page was told to open at the next start ("Remember"), or <see langword="null"/>.</summary>
	public string? RememberedProject { get; init; }

	/// <summary>The width of the main window of the old IDE.</summary>
	public int WindowWidth { get; init; } = DefaultWindowWidth;

	/// <summary>The height of the main window of the old IDE.</summary>
	public int WindowHeight { get; init; } = DefaultWindowHeight;

	/// <summary>Whether the main window of the old IDE opened maximized.</summary>
	public bool OpenMaximized { get; init; }

	/// <summary>
	/// Gets a value indicating whether the size is the one that the old IDE opened at.
	/// </summary>
	/// <remarks>
	/// The released old IDE (master, v2.0.2) is DPI-unaware: its app.manifest says <c>dpiAware false</c> and <c>dpiAwareness unaware</c>, so Windows virtualizes it and the size that it saved
	/// is in 96 dpi units, the same as the units of WPF, at any display scale. Only the unreleased per-monitor build of the rework branch (e4e045d8e) saved device pixels. So the default
	/// is 1070 x 640 at every scale, and the size is imported as it is; do not scale it by the display scale.
	/// </remarks>
	public bool HasDefaultWindowSize
		=> WindowWidth == DefaultWindowWidth && WindowHeight == DefaultWindowHeight;
}
