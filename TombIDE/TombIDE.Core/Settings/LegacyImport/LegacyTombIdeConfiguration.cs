using System;
using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Settings.LegacyImport;

/// <summary>
/// The settings of the old TombIDE (<c>TombIDEConfiguration.xml</c>) that the new IDE has a place for. A field that the file does not have keeps the value that the old IDE
/// would have used.
/// </summary>
public sealed record LegacyTombIdeConfiguration
{
	private static readonly double[] s_commonScales = [1.0, 1.25, 1.5, 1.75, 2.0, 2.25, 2.5, 3.0, 3.5, 4.0];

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
	/// Gets a value indicating whether the size is the one that the old IDE opened at, scaled by the display scale of a common setting (100 %, 125 %, 150 % and so on): the old IDE saved its
	/// size in pixels, so a user who never resized the window at 150 % has 1605 x 960, which is the default and not a choice.
	/// </summary>
	public bool HasDefaultWindowSize
		=> s_commonScales.Any(scale => Math.Abs(WindowWidth - (DefaultWindowWidth * scale)) <= 1.0 && Math.Abs(WindowHeight - (DefaultWindowHeight * scale)) <= 1.0);
}
