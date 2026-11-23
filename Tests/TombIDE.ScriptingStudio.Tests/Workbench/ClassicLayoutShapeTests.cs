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
	public void TheClassicLayout_HasTheBottomDockUnderTheLeftTheDocumentsAndTheRightDock() => WpfTestHost.RunAsync(async () =>
	{
		var titles = StudioPaneIds.All.ToDictionary(static id => id, static id => id);
		string text = await StudioLayoutPresets.CreatePanelsAsync(StudioLayoutPresets.ClassicName, titles, new UiDispatcherStub());
		XElement root = XDocument.Parse(text).Root!.Element("RootPanel")!;

		Assert.AreEqual("Vertical", (string?)root.Attribute("Orientation"), "The root is a vertical split.");

		XElement[] parts = [.. root.Elements()];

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
	public void TheDefaultLayout_IsNotChanged() => WpfTestHost.RunAsync(async () =>
	{
		var titles = StudioPaneIds.All.ToDictionary(static id => id, static id => id);
		string text = await StudioLayoutPresets.CreatePanelsAsync(StudioLayoutPresets.DefaultName, titles, new UiDispatcherStub());
		XElement root = XDocument.Parse(text).Root!.Element("RootPanel")!;

		Assert.AreEqual("Horizontal", (string?)root.Attribute("Orientation"));
	});

	[TestMethod]
	public void TheFullWidthBottom_LosesNoPaneOfTheColumn_WhateverTheShapeThePresenterWrites()
	{
		const string panels = """
			<LayoutRoot>
			  <RootPanel Orientation="Horizontal">
			    <LayoutAnchorablePane><LayoutAnchorable Title="Outline" ContentId="outline" /></LayoutAnchorablePane>
			    <LayoutPanel Orientation="Vertical">
			      <LayoutDocumentPaneGroup><LayoutDocumentPane /></LayoutDocumentPaneGroup>
			      <LayoutAnchorablePane><LayoutAnchorable Title="Problems" ContentId="problems" /></LayoutAnchorablePane>
			      <LayoutAnchorablePane><LayoutAnchorable Title="Output" ContentId="output" /></LayoutAnchorablePane>
			    </LayoutPanel>
			    <LayoutAnchorablePane><LayoutAnchorable Title="Explorer" ContentId="explorer" /></LayoutAnchorablePane>
			    <LayoutDocumentPaneGroup />
			  </RootPanel>
			</LayoutRoot>
			""";

		string changed = FullWidthBottom.Apply(panels);
		string[] before = [.. XDocument.Parse(panels).Descendants("LayoutAnchorable").Select(static element => (string)element.Attribute("ContentId")!).Order()];
		string[] after = [.. XDocument.Parse(changed).Descendants("LayoutAnchorable").Select(static element => (string)element.Attribute("ContentId")!).Order()];

		Assert.AreNotEqual(panels, changed, "The shape was transformed.");
		CollectionAssert.AreEqual(before, after, "Every pane that the column held is still in the layout.");
	}
}
