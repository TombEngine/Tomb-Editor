using System.Collections.Generic;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Settings;

/// <summary>
/// What the shell keeps between runs for the user, in the configuration folder (the settings of the IDE itself, not of a project): the verified Visual Studio Code, the answer about its Lua
/// extension, the program shortcuts of the sidebar, and the height that the user gave the Output pane of the Level Manager.
/// </summary>
public sealed record IdeSettings
{
	/// <summary>The verified path of Visual Studio Code (<c>code</c> from the path, or the full path of its <c>bin\code</c> file), or <see langword="null"/> when none was verified yet.</summary>
	public string? VsCodePath { get; init; }

	/// <summary>Whether the user chose not to be asked to install the Lua extension of Visual Studio Code again ("Don't Ask Again").</summary>
	public bool DoNotAskToInstallLuaExtension { get; init; }

	/// <summary>The programs of the sidebar shortcuts, in order, or <see langword="null"/> when the user never changed them: the sidebar then shows the tools of the suite.</summary>
	public IReadOnlyList<string>? SidebarShortcuts { get; init; }

	/// <summary>The height in pixels that the user gave the Output pane of the Level Manager by dragging its splitter, or <see langword="null"/> when they never did. It is the same for every project.</summary>
	public double? BuildOutputHeight { get; init; }

	/// <summary>
	/// The screen shape that the previews of the Game page show the pictures on (it replaces the 4:3 or 16:9 choice of the old page), or <see langword="null"/> when the user never chose
	/// one; the page then shows 16:9. It is one choice for the page and the same for every project.
	/// </summary>
	public ScreenShape? GamePreviewShape { get; init; }

	/// <summary>
	/// The id of the color theme of the window (<c>darkui.dark</c>, <c>darkui.light</c>, <c>user.&lt;file&gt;</c> and so on, the ids of the theme catalog), or <see langword="null"/> when the user never chose one: the window then
	/// shows the built-in Dark theme. It is one choice for the IDE and the same for every project.
	/// </summary>
	public string? ColorTheme { get; init; }

	/// <summary>
	/// The choice "Text rendering" of the Classic theme, by name (<c>Aliased</c>, <c>Smooth</c> or <c>SmoothInScriptEditor</c>), or <see langword="null"/> when the user never chose: the text is then aliased, as the theme draws
	/// it. The other themes draw smooth text and ignore the choice. It is one choice for the IDE and the same for every project.
	/// </summary>
	public string? TextRendering { get; init; }

	/// <summary>Where the main window was when it closed, or <see langword="null"/> when it never was saved: the window then opens at its default size, centered.</summary>
	public WindowPlacement? MainWindow { get; init; }

	/// <summary>Whether the IDE opens the project that was in front when it was closed, instead of the start page. Off by default; a start that was told what to open, or that restarts the IDE, ignores it.</summary>
	public bool OpenLastProjectAtStartup { get; init; }

	/// <summary>The project file of the project that was in front when the IDE closed, or <see langword="null"/> when the start page was in front (Back to start forgets the project).</summary>
	public string? LastProjectFile { get; init; }

	/// <summary>Whether TombIDE looks for a newer version of the suite by itself (a few seconds after it started, and every 12 hours while it stays open). On by default; the Check for Updates command of the Help menu works either way.</summary>
	public bool CheckForUpdatesAutomatically { get; init; } = true;

	/// <summary>The ids of the extensions that the user turned on in TombIDE, or <see langword="null"/> when they never changed one: no extension is on by itself.</summary>
	public IReadOnlyList<string>? ExtensionsTurnedOn { get; init; }

	/// <summary>The ids of the extensions whose item in the status bar the user has hidden, or <see langword="null"/> when the user never hid one.</summary>
	public IReadOnlyList<string>? ExtensionsHiddenInStatusBar { get; init; }

	/// <summary>The values of the options of the extensions, by the id of the extension and the id of the option, or <see langword="null"/> when the user never changed one.</summary>
	public IReadOnlyDictionary<string, string>? ExtensionOptions { get; init; }

	/// <summary>Where the windows of the extensions were, as texts by the key of each, or <see langword="null"/> when none was opened.</summary>
	public IReadOnlyDictionary<string, string>? ExtensionWindows { get; init; }
}
