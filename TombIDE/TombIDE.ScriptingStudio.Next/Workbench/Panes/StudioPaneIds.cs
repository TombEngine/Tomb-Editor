using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Workbench.Panes;

/// <summary>
/// The ids of the docked panes of the studio (plan T15). An id is the <c>ContentId</c> that the dock saves with a layout, so it never
/// changes once released.
/// </summary>
public static class StudioPaneIds
{
	/// <summary>The file explorer.</summary>
	public const string Explorer = "explorer";

	/// <summary>The outline of the active document.</summary>
	public const string Outline = "outline";

	/// <summary>The Script Catalog (the reference data of the languages).</summary>
	public const string ScriptCatalog = "scriptCatalog";

	/// <summary>The problems of the project.</summary>
	public const string Problems = "problems";

	/// <summary>The output of the compiler.</summary>
	public const string Output = "output";

	/// <summary>The search inputs and results of find in files.</summary>
	public const string FindInFiles = "findInFiles";

	/// <summary>The results of find all references.</summary>
	public const string References = "references";

	/// <summary>Gets every pane, in the order the default layout lists them.</summary>
	public static IReadOnlyList<string> All { get; } = [Explorer, Outline, ScriptCatalog, Problems, Output, FindInFiles, References];
}
