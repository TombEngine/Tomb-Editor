using Nickelony.CodeKit.Documents.Views.Layout;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Documents;

namespace TombIDE.ScriptingStudio.Workbench.Session;

/// <summary>
/// The open tabs of a project as the studio remembers them, in <c>.tide\state\tabs.json</c> (plan T6, T46).
/// </summary>
/// <param name="Version">The version of the form; a file of another version is read as no state, and the next save replaces it.</param>
/// <param name="Tabs">The tabs in layout order, each file once.</param>
/// <param name="Active">The workspace key of the file of the active tab, or <see langword="null"/> when none was.</param>
/// <param name="ActiveEditorId">The editor of the active tab, which tells the tabs of one file apart (the table and the code); <see langword="null"/> in a file written before it was kept.</param>
internal sealed record TabsState(int Version, IReadOnlyList<TabState> Tabs, string? Active, string? ActiveEditorId = null)
{
	/// <summary>The version that this build writes and reads.</summary>
	public const int CurrentVersion = 1;

	/// <summary>The name of the file in <c>state\</c>.</summary>
	public const string FileName = "tabs.json";
}

/// <summary>
/// One remembered tab.
/// </summary>
/// <param name="Key">The workspace key of the file (relative to the project root with slashes, or the full path of a file in a script folder elsewhere).</param>
/// <param name="CaretLine">The line of the caret, 1-based.</param>
/// <param name="CaretColumn">The column of the caret, 1-based.</param>
/// <param name="FirstVisibleLine">The first line the tab showed, 1-based.</param>
/// <param name="Pinned">Whether the tab was pinned.</param>
internal sealed record TabState(string Key, int CaretLine, int CaretColumn, int FirstVisibleLine, bool Pinned, string? EditorId = null);

/// <summary>
/// The arrangement of a project in <c>.tide\state\layout.json</c>: the name of the layout in force, the groups of the editors, and the panels.
/// </summary>
/// <param name="Version">The version of the form; a file of another version is read as no state, and the next save replaces it.</param>
/// <param name="ActiveLayout">The name of the layout in force, or <see langword="null"/> for the layout in force in the last project.</param>
/// <param name="Panels">The text that AvalonDock writes for the panels (their side, size, visibility and tabs).</param>
/// <param name="Editors">The groups, tabs and windows of the editor area.</param>
/// <param name="ReferenceGroup">The id and side of the reference group, or <see langword="null"/> in a file written before the group existed.</param>
internal sealed record LayoutState(int Version, string? ActiveLayout, string Panels, EditorLayoutState Editors, ReferenceGroupState? ReferenceGroup = null)
{
	/// <summary>The version that this build writes and reads.</summary>
	public const int CurrentVersion = 1;

	/// <summary>The name of the file in <c>state\</c>.</summary>
	public const string FileName = "layout.json";
}
