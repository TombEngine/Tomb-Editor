using System.Xml.Linq;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The Classic layout is the arrangement of the WinForms studio (owner feedback F10): the bottom dock spans the full width of the window, under the left dock, the
/// documents and the right dock.
/// </summary>
[TestClass]
public class ClassicLayoutShapeTests
{
	[TestMethod]
	public void TheClassicLayout_HasTheBottomDockUnderTheLeftTheDocumentsAndTheRightDock() => WpfTestHost.Run(() =>
	{
		var titles = StudioPaneIds.All.ToDictionary(static id => id, static id => id);
		string text = StudioLayoutPresets.CreatePanels(StudioLayoutPresets.ClassicName, titles, new UiDispatcherStub());
		XElement root = XDocument.Parse(text).Root!.Element("RootPanel")!;

		Assert.AreEqual("Vertical", (string?)root.Attribute("Orientation"), "The root is a vertical split.");

		// The empty documents group that the presenter keeps at the root is its own, and a restore replaces it with the editor area.
		XElement[] parts = [.. root.Elements().Where(static element => element.Name.LocalName != "LayoutDocumentPaneGroup")];

		Assert.AreEqual(2, parts.Length, "A row above and the bottom dock below.");
		Assert.AreEqual("LayoutPanel", parts[0].Name.LocalName);
		Assert.AreEqual("Horizontal", (string?)parts[0].Attribute("Orientation"));

		string[] row = [.. parts[0].Elements().Select(static element => element.Name.LocalName == "LayoutAnchorablePane" ? (string)element.Elements().First().Attribute("ContentId")! : element.Name.LocalName)];

		CollectionAssert.AreEqual(new[] { StudioPaneIds.Outline, "LayoutDocumentPaneGroup", StudioPaneIds.Explorer }, row, "The left dock, the documents and the right dock.");

		Assert.AreEqual("LayoutAnchorablePane", parts[1].Name.LocalName);
		CollectionAssert.AreEqual(
			new[] { StudioPaneIds.ScriptCatalog, StudioPaneIds.Output, StudioPaneIds.FindInFiles, StudioPaneIds.Problems, StudioPaneIds.References },
			parts[1].Elements().Select(static element => (string)element.Attribute("ContentId")!).ToArray());
		Assert.AreEqual("200", (string?)parts[1].Attribute("DockHeight"));
	});

	[TestMethod]
	public void TheDefaultLayout_IsNotChanged() => WpfTestHost.Run(() =>
	{
		var titles = StudioPaneIds.All.ToDictionary(static id => id, static id => id);
		string text = StudioLayoutPresets.CreatePanels(StudioLayoutPresets.DefaultName, titles, new UiDispatcherStub());
		XElement root = XDocument.Parse(text).Root!.Element("RootPanel")!;

		Assert.AreEqual("Horizontal", (string?)root.Attribute("Orientation"));
	});

	[TestMethod]
	public void TheClassicLayout_LosesNoPane_AndStandsOnTheFrameThatTheLibraryWrites() => WpfTestHost.Run(() =>
	{
		var titles = StudioPaneIds.All.ToDictionary(static id => id, static id => id);

		foreach (string name in StudioLayoutPresets.BuiltInNames)
		{
			string text = StudioLayoutPresets.CreatePanels(name, titles, new UiDispatcherStub());
			string[] written = [.. XDocument.Parse(text).Descendants("LayoutAnchorable").Select(static element => (string)element.Attribute("ContentId")!).Order()];
			string[] placed = [.. StudioLayoutPresets.PlacementsOf(name).Select(static placement => placement.Id).Order()];

			CollectionAssert.AreEqual(placed, written, $"{name}: every pane of the layout is in its text exactly once.");
		}
	});
}
