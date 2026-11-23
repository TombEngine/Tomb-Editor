using AvalonDock;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// The two built-in layouts of the studio (plan T15): "Default" and "Classic". Each is the text of an AvalonDock layout that names the panes
/// by their ids and says where they stand; the dock applies it with <c>RestorePanels</c>, and the editor area is shown in it again.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>"Default": no left column, so the editor gets the width. The right column is split in half: the file explorer and the
/// outline as tabs above, the Script Catalog below. The bottom group holds problems, compiler output, find in files and references.</description></item>
/// <item><description>"Classic": the arrangement of the WinForms studio: the outline on the left, the file explorer on the right, and one bottom group
/// of the Script Catalog, compiler output, find in files, problems and references.</description></item>
/// </list>
/// The text is made from a layout model in memory, so no XML is written by hand and a change of AvalonDock's format follows by itself.
/// </remarks>
internal static class StudioLayoutPresets
{
	/// <summary>The name of the default layout.</summary>
	public const string DefaultName = "Default";

	/// <summary>The name of the layout that the WinForms studio had.</summary>
	public const string ClassicName = "Classic";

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
	/// Creates the panel text of a built-in layout.
	/// </summary>
	/// <param name="name">The name of the layout.</param>
	/// <param name="titles">The title of each pane by its id.</param>
	/// <returns>The text that <c>EditorAvalonDockPresenter.RestorePanels</c> reads.</returns>
	/// <exception cref="ArgumentException">The name is not a built-in layout.</exception>
	public static string CreatePanels(string name, IReadOnlyDictionary<string, string> titles)
	{
		LayoutPanel rootPanel = name.Trim().ToLowerInvariant() switch
		{
			"default" => CreateDefault(titles),
			"classic" => CreateClassic(titles),
			_ => throw new ArgumentException($"'{name}' is not a built-in layout.", nameof(name))
		};

		var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = rootPanel } };

		using var writer = new StringWriter();

		new XmlLayoutSerializer(manager).Serialize(writer);

		return writer.ToString();
	}

	private static LayoutPanel CreateDefault(IReadOnlyDictionary<string, string> titles)
	{
		var center = new LayoutPanel { Orientation = Orientation.Vertical };

		center.Children.Add(CreateEditorArea());
		center.Children.Add(CreatePane(titles, new GridLength(220.0), height: true, StudioPaneIds.Problems, StudioPaneIds.Output, StudioPaneIds.FindInFiles, StudioPaneIds.References));

		var right = new LayoutAnchorablePaneGroup { Orientation = Orientation.Vertical, DockWidth = new GridLength(320.0) };

		right.Children.Add(CreatePane(titles, new GridLength(1.0, GridUnitType.Star), height: true, StudioPaneIds.Explorer, StudioPaneIds.Outline));
		right.Children.Add(CreatePane(titles, new GridLength(1.0, GridUnitType.Star), height: true, StudioPaneIds.ScriptCatalog));

		var root = new LayoutPanel { Orientation = Orientation.Horizontal };

		root.Children.Add(center);
		root.Children.Add(right);

		return root;
	}

	private static LayoutPanel CreateClassic(IReadOnlyDictionary<string, string> titles)
	{
		var center = new LayoutPanel { Orientation = Orientation.Vertical };

		center.Children.Add(CreateEditorArea());
		center.Children.Add(
			CreatePane(
				titles,
				new GridLength(200.0),
				height: true,
				StudioPaneIds.ScriptCatalog,
				StudioPaneIds.Output,
				StudioPaneIds.FindInFiles,
				StudioPaneIds.Problems,
				StudioPaneIds.References));

		var root = new LayoutPanel { Orientation = Orientation.Horizontal };

		root.Children.Add(CreatePane(titles, new GridLength(250.0), height: false, StudioPaneIds.Outline));
		root.Children.Add(center);
		root.Children.Add(CreatePane(titles, new GridLength(250.0), height: false, StudioPaneIds.Explorer));

		return root;
	}

	// The editor area stands in the centre as an empty group: the dock fills it from the editor layout, and ignores the documents of a saved text.
	private static LayoutDocumentPaneGroup CreateEditorArea()
		=> new(new LayoutDocumentPane());

	private static LayoutAnchorablePane CreatePane(IReadOnlyDictionary<string, string> titles, GridLength size, bool height, params string[] ids)
	{
		var pane = new LayoutAnchorablePane();

		if (height)
			pane.DockHeight = size;
		else
			pane.DockWidth = size;

		foreach (string id in ids)
		{
			pane.Children.Add(
				new LayoutAnchorable
				{
					ContentId = id,
					Title = titles.TryGetValue(id, out string? title) ? title : id,
					CanClose = false,
					CanFloat = true,
					CanDockAsTabbedDocument = false
				});
		}

		return pane;
	}
}
