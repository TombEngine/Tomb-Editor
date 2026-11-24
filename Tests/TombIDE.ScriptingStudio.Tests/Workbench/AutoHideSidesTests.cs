using AvalonDock;
using AvalonDock.Layout;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The auto-hide tab of a pane goes to the edge that the pane stands at (owner feedback F15), however deep the pane is nested: AvalonDock answers from the nearest panel
/// only, which put the tab of the file explorer (in a column split vertically) on the top edge.
/// </summary>
[TestClass]
public class AutoHideSidesTests
{
	private static LayoutAnchorablePane Pane(string id)
		=> new(new LayoutAnchorable { ContentId = id });

	private static LayoutDocumentPaneGroup Documents()
		=> new(new LayoutDocumentPane());

	[TestMethod]
	public void InTheDefaultShape_TheNestedRightColumnIsRight_AndTheBottomPaneIsBottom()
	{
		LayoutAnchorablePane explorer = Pane("explorer");
		LayoutAnchorablePane catalog = Pane("catalog");
		LayoutAnchorablePane problems = Pane("problems");

		var column = new LayoutPanel { Orientation = Orientation.Vertical };

		column.Children.Add(Documents());
		column.Children.Add(problems);

		var right = new LayoutPanel { Orientation = Orientation.Vertical };

		right.Children.Add(explorer);
		right.Children.Add(catalog);

		var root = new LayoutRoot { RootPanel = new LayoutPanel { Orientation = Orientation.Horizontal } };

		root.RootPanel.Children.Add(column);
		root.RootPanel.Children.Add(right);

		Assert.AreEqual(AnchorSide.Right, AutoHideSides.SideOf(explorer));
		Assert.AreEqual(AnchorSide.Right, AutoHideSides.SideOf(catalog));
		Assert.AreEqual(AnchorSide.Bottom, AutoHideSides.SideOf(problems));
	}

	[TestMethod]
	public void InTheClassicShape_TheLeftAndRightDocksAndTheFullWidthBottomDockAreEachOnTheirEdge()
	{
		LayoutAnchorablePane left = Pane("outline");
		LayoutAnchorablePane right = Pane("explorer");
		LayoutAnchorablePane bottom = Pane("problems");

		var row = new LayoutPanel { Orientation = Orientation.Horizontal };

		row.Children.Add(left);
		row.Children.Add(Documents());
		row.Children.Add(right);

		var root = new LayoutRoot { RootPanel = new LayoutPanel { Orientation = Orientation.Vertical } };

		root.RootPanel.Children.Add(row);
		root.RootPanel.Children.Add(bottom);

		Assert.AreEqual(AnchorSide.Left, AutoHideSides.SideOf(left));
		Assert.AreEqual(AnchorSide.Right, AutoHideSides.SideOf(right));
		Assert.AreEqual(AnchorSide.Bottom, AutoHideSides.SideOf(bottom));
	}

	[TestMethod]
	public void APaneInAPanelWithoutDocumentsAnywhere_HasNoEdge()
	{
		LayoutAnchorablePane only = Pane("only");
		var root = new LayoutRoot { RootPanel = new LayoutPanel { Orientation = Orientation.Horizontal } };

		root.RootPanel.Children.Add(only);

		Assert.IsNull(AutoHideSides.SideOf(only));
	}

	private static (DockingManager Manager, LayoutAnchorable Explorer) CreateDefaultShape()
	{
		var explorer = new LayoutAnchorable { ContentId = "explorer", Title = "Explorer" };

		var column = new LayoutPanel { Orientation = Orientation.Vertical };

		column.Children.Add(Documents());
		column.Children.Add(Pane("problems"));

		var right = new LayoutPanel { Orientation = Orientation.Vertical };

		right.Children.Add(new LayoutAnchorablePane(explorer));
		right.Children.Add(Pane("catalog"));

		var root = new LayoutRoot { RootPanel = new LayoutPanel { Orientation = Orientation.Horizontal } };

		root.RootPanel.Children.Add(column);
		root.RootPanel.Children.Add(right);

		return (new DockingManager { Layout = root }, explorer);
	}

	[TestMethod]
	public void TheTabOfAPaneInTheNestedColumn_GoesToTheRightEdge_WhereAvalonDockAloneWouldPutItOnTheTop() => WpfTestHost.Run(() =>
	{
		// AvalonDock alone: the pane is in a column split vertically, so it is taken for a pane above the documents.
		(DockingManager plain, LayoutAnchorable plainExplorer) = CreateDefaultShape();

		plainExplorer.ToggleAutoHide();
		WpfTestHost.Flush();

		Assert.IsInstanceOfType(plainExplorer.Parent, typeof(LayoutAnchorGroup));
		Assert.AreEqual(AnchorSide.Top, ((LayoutAnchorSide)plainExplorer.Parent.Parent).Side, "Without the keeper the tab is on the wrong edge (the bug of the owner).");

		// With the keeper the group is moved to the edge of the pane.
		(DockingManager manager, LayoutAnchorable explorer) = CreateDefaultShape();

		using var sides = new AutoHideSides(manager);

		sides.Remember();
		explorer.ToggleAutoHide();
		WpfTestHost.Flush();
		WpfTestHost.Flush();

		Assert.AreEqual(AnchorSide.Right, ((LayoutAnchorSide)explorer.Parent.Parent).Side, "The tab is on the right edge, like the pane.");
		GC.KeepAlive(plain);
	});
}
