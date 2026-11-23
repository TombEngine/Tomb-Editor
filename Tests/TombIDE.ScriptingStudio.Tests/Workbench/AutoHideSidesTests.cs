using AvalonDock.Layout;
using System.Windows.Controls;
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
}
