using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Docking;
using Nickelony.Toolkit.Docking.AvalonDock.Wpf;
using Nickelony.Toolkit.EditorGroups;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// The two built-in layouts of the studio (plan T15): "Default" and "Classic". Each one says where every pane stands, on an edge of the editor
/// area or beside another pane (<see cref="DockedPanel.AnchorId"/> and <see cref="DockedPanel.Relation"/>); the text that is stored for it is
/// what the CodeKit AvalonDock presenter writes for those placements, and the dock applies it with <c>RestorePanels</c>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>"Default": no left column, so the editor gets the width. The right column is split in half: the file explorer and the
/// outline as tabs above, the Script Catalog below. The bottom group holds problems, compiler output, find in files and references.</description></item>
/// <item><description>"Classic": the arrangement of the WinForms studio: the outline on the left, the file explorer on the right, and one bottom group
/// of the Script Catalog, compiler output, find in files, problems and references.</description></item>
/// </list>
/// No part of the text is written by hand: the relations cover every arrangement of the two layouts (the editor area is the presenter's own), so a
/// change of AvalonDock's format follows by itself.
/// </remarks>
internal static class StudioLayoutPresets
{
	/// <summary>The name of the default layout.</summary>
	public const string DefaultName = "Default";

	/// <summary>The name of the layout that the WinForms studio had.</summary>
	public const string ClassicName = "Classic";

	private static readonly PanePlacement[] s_default =
	[
		new(StudioPaneIds.Explorer, DockedPanelSide.Right, 320.0),
		new(StudioPaneIds.Outline, DockedPanelSide.Right, 320.0, StudioPaneIds.Explorer, DockedPanelRelationKind.TabbedWith),
		new(StudioPaneIds.ScriptCatalog, DockedPanelSide.Right, 320.0, StudioPaneIds.Explorer, DockedPanelRelationKind.Below),
		new(StudioPaneIds.Problems, DockedPanelSide.Bottom, 220.0),
		new(StudioPaneIds.Output, DockedPanelSide.Bottom, 220.0, StudioPaneIds.Problems, DockedPanelRelationKind.TabbedWith),
		new(StudioPaneIds.FindInFiles, DockedPanelSide.Bottom, 220.0, StudioPaneIds.Problems, DockedPanelRelationKind.TabbedWith),
		new(StudioPaneIds.References, DockedPanelSide.Bottom, 220.0, StudioPaneIds.Problems, DockedPanelRelationKind.TabbedWith)
	];

	private static readonly PanePlacement[] s_classic =
	[
		new(StudioPaneIds.Outline, DockedPanelSide.Left, 250.0),
		new(StudioPaneIds.Explorer, DockedPanelSide.Right, 250.0),
		new(StudioPaneIds.ScriptCatalog, DockedPanelSide.Bottom, 200.0),
		new(StudioPaneIds.Output, DockedPanelSide.Bottom, 200.0, StudioPaneIds.ScriptCatalog, DockedPanelRelationKind.TabbedWith),
		new(StudioPaneIds.FindInFiles, DockedPanelSide.Bottom, 200.0, StudioPaneIds.ScriptCatalog, DockedPanelRelationKind.TabbedWith),
		new(StudioPaneIds.Problems, DockedPanelSide.Bottom, 200.0, StudioPaneIds.ScriptCatalog, DockedPanelRelationKind.TabbedWith),
		new(StudioPaneIds.References, DockedPanelSide.Bottom, 200.0, StudioPaneIds.ScriptCatalog, DockedPanelRelationKind.TabbedWith)
	];

	/// <summary>Gets the names of the built-in layouts, in menu order.</summary>
	public static IReadOnlyList<string> BuiltInNames { get; } = [DefaultName, ClassicName];

	/// <summary>
	/// Tells whether a name belongs to a built-in layout, which is re-seeded at startup and never deleted or overwritten.
	/// </summary>
	/// <param name="name">The name, compared ignoring case.</param>
	/// <returns><see langword="true"/> for a built-in layout.</returns>
	public static bool IsBuiltIn(string? name)
		=> name is not null && BuiltInNames.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Gets where each pane of a built-in layout stands. A pane follows the pane it stands beside, so the list is in the order the dock adds them.
	/// </summary>
	/// <param name="name">The name of the layout, compared ignoring case.</param>
	/// <returns>One placement for every pane.</returns>
	/// <exception cref="ArgumentException">The name is not a built-in layout.</exception>
	public static IReadOnlyList<PanePlacement> PlacementsOf(string name)
		=> name.Trim().ToLowerInvariant() switch
		{
			"default" => s_default,
			"classic" => s_classic,
			_ => throw new ArgumentException($"'{name}' is not a built-in layout.", nameof(name))
		};

	/// <summary>
	/// Creates the panel text of a built-in layout: the panes are placed in a dock that is never shown, and the text of that dock is captured.
	/// </summary>
	/// <param name="name">The name of the layout.</param>
	/// <param name="titles">The title of each pane by its id.</param>
	/// <param name="dispatcher">The UI dispatcher; the call belongs to the UI thread.</param>
	/// <returns>The text that <c>EditorAvalonDockPresenter.RestorePanels</c> reads.</returns>
	/// <exception cref="ArgumentException">The name is not a built-in layout.</exception>
	public static string CreatePanels(string name, IReadOnlyDictionary<string, string> titles, IUiDispatcher dispatcher)
	{
		IReadOnlyList<PanePlacement> placements = PlacementsOf(name);

		// The presenter needs a layout and a closer to exist; neither is used, because no tab is ever opened in this dock.
		var layout = new EditorLayout();
		var closer = new EditorTabCloser(layout, static _ => false, static (_, _) => Task.FromResult(EditorTabCloseDecision.Keep), dispatcher);

		var hooks = new EditorAvalonDockPresenterHooks
		{
			GetTitle = static tab => tab.DocumentUri.ToString(),
			GetContent = static _ => new Border()
		};

		// The WinForms studio has the bottom dock under the left and right docks too, which the presenter frames when it is asked to.
		var options = new EditorAvalonDockPresenterOptions { SpanBottomFullWidth = string.Equals(name.Trim(), ClassicName, StringComparison.OrdinalIgnoreCase) };

		using var presenter = new EditorAvalonDockPresenter(layout, closer, dispatcher, hooks, options);

		foreach (PanePlacement placement in placements)
			presenter.AddPanel(placement.ToPanel(titles.TryGetValue(placement.Id, out string? title) ? title : placement.Id, new Border()));

		return presenter.CapturePanels();
	}
}
