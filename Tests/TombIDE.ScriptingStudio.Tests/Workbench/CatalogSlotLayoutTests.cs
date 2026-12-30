using System.Xml.Linq;
using TombIDE.ScriptingStudio.Tests.Features;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The Script Catalog in a layout for a language that has none: a shown Outline stays where it is, only the catalog goes, no pane is left
/// empty, an Outline that is not shown takes the slot, and a layout that is saved from such a dock has the catalog in its place again.
/// </summary>
[TestClass]
public class CatalogSlotLayoutTests
{
	private static string[] Ids(string panels)
		=> [.. XDocument.Parse(panels).Descendants("LayoutAnchorable").Select(static element => (string)element.Attribute("ContentId")!)];

	[TestMethod]
	public void ALayoutWithoutACatalog_KeepsAVisibleOutlineWhereItIs_AndOnlyTheCatalogGoes()
	{
		CatalogSlotRewrite changed = CatalogSlotLayout.ReplaceCatalogWithOutline(CatalogPaneDesignTests.TwoGroupsLayout, "Outline");

		CollectionAssert.AreEqual(new[] { "explorer", StudioPaneIds.Outline, "problems" }, Ids(changed.Panels), "The Outline stays tabbed with the explorer; the catalog is gone.");
		Assert.AreEqual(CatalogSlotChange.CatalogRemoved, changed.Undo!.Change);
	}

	[TestMethod]
	public void AnOutlineThatIsAloneInItsPane_StaysThere_AndTheLeftPaneIsNotEmptied()
	{
		const string classic = """
			<LayoutRoot>
			  <RootPanel Orientation="Vertical">
			    <LayoutPanel Orientation="Horizontal">
			      <LayoutAnchorablePane DockWidth="250"><LayoutAnchorable Title="Outline" ContentId="outline" /></LayoutAnchorablePane>
			      <LayoutDocumentPaneGroup />
			    </LayoutPanel>
			    <LayoutAnchorablePane DockHeight="220">
			      <LayoutAnchorable Title="Script Catalog" ContentId="scriptCatalog" />
			      <LayoutAnchorable Title="Problems" ContentId="problems" />
			    </LayoutAnchorablePane>
			  </RootPanel>
			</LayoutRoot>
			""";

		CatalogSlotRewrite changed = CatalogSlotLayout.ReplaceCatalogWithOutline(classic, "Outline");

		CollectionAssert.AreEqual(new[] { StudioPaneIds.Outline, "problems" }, Ids(changed.Panels), "The Outline keeps the left dock and Problems keeps the bottom one.");
	}

	[TestMethod]
	public void AnOutlineThatIsNotShown_TakesTheSlotOfTheCatalog_AndOnceOnly()
	{
		const string hiddenOutline = """
			<LayoutRoot>
			  <RootPanel Orientation="Horizontal">
			    <LayoutAnchorablePane DockHeight="200">
			      <LayoutAnchorable Title="Script Catalog" ContentId="scriptCatalog" />
			      <LayoutAnchorable Title="Problems" ContentId="problems" />
			    </LayoutAnchorablePane>
			  </RootPanel>
			  <Hidden><LayoutAnchorable Title="Outline" ContentId="outline" /></Hidden>
			</LayoutRoot>
			""";

		CatalogSlotRewrite changed = CatalogSlotLayout.ReplaceCatalogWithOutline(hiddenOutline, "Outline");

		CollectionAssert.AreEqual(new[] { StudioPaneIds.Outline, "problems" }, Ids(changed.Panels), "The Outline stands where the catalog stood and is nowhere else.");
		Assert.AreEqual(CatalogSlotChange.OutlineInSlot, changed.Undo!.Change);
	}

	[TestMethod]
	public void AHiddenCatalog_IsRemoved_AndTheVisibleOutlineIsUntouched()
	{
		const string hiddenCatalog = """
			<LayoutRoot>
			  <RootPanel Orientation="Horizontal">
			    <LayoutAnchorablePane><LayoutAnchorable Title="Outline" ContentId="outline" /></LayoutAnchorablePane>
			  </RootPanel>
			  <Hidden><LayoutAnchorable Title="Script Catalog" ContentId="scriptCatalog" /></Hidden>
			</LayoutRoot>
			""";

		CatalogSlotRewrite changed = CatalogSlotLayout.ReplaceCatalogWithOutline(hiddenCatalog, "Outline");

		CollectionAssert.AreEqual(new[] { StudioPaneIds.Outline }, Ids(changed.Panels));
		Assert.AreEqual(1, XDocument.Parse(changed.Panels).Descendants("LayoutAnchorablePane").Count(), "No pane was emptied or removed.");
	}

	[TestMethod]
	public void TheShapeThatASavedLayoutKeeps_IsTheOneWithTheCatalog_WhateverTheLanguageOfTheProject()
	{
		// Tabbed with Problems: the catalog goes back to its index in the pane.
		CatalogSlotRewrite tabbed = CatalogSlotLayout.ReplaceCatalogWithOutline(CatalogPaneDesignTests.TwoGroupsLayout, "Outline");

		CollectionAssert.AreEqual(new[] { "explorer", StudioPaneIds.Outline, StudioPaneIds.ScriptCatalog, "problems" }, Ids(CatalogSlotLayout.Restore(tabbed.Panels, tabbed.Undo!)));

		// Alone in its pane (the Default shape): the pane comes back into the panel that held it, at its index and with its size.
		const string aloneInPane = """
			<LayoutRoot>
			  <RootPanel Orientation="Horizontal">
			    <LayoutPanel Orientation="Vertical" DockWidth="320">
			      <LayoutAnchorablePane DockHeight="150"><LayoutAnchorable Title="File Explorer" ContentId="explorer" /></LayoutAnchorablePane>
			      <LayoutAnchorablePane DockHeight="250"><LayoutAnchorable Title="Script Catalog" ContentId="scriptCatalog" /></LayoutAnchorablePane>
			      <LayoutAnchorablePane DockHeight="100"><LayoutAnchorable Title="Outline" ContentId="outline" /></LayoutAnchorablePane>
			    </LayoutPanel>
			  </RootPanel>
			</LayoutRoot>
			""";

		CatalogSlotRewrite sole = CatalogSlotLayout.ReplaceCatalogWithOutline(aloneInPane, "Outline");

		CollectionAssert.AreEqual(new[] { "explorer", StudioPaneIds.Outline }, Ids(sole.Panels), "The pane of the catalog is gone, not left empty.");

		string restored = CatalogSlotLayout.Restore(sole.Panels, sole.Undo!);
		XElement[] panes = [.. XDocument.Parse(restored).Descendants("LayoutAnchorablePane")];

		CollectionAssert.AreEqual(new[] { "explorer", StudioPaneIds.ScriptCatalog, StudioPaneIds.Outline }, panes.Select(static pane => (string)pane.Element("LayoutAnchorable")!.Attribute("ContentId")!).ToArray());
		Assert.AreEqual("250", (string?)panes[1].Attribute("DockHeight"));

		// The Outline in the slot of the catalog is the catalog again, and the Outline that was hidden is hidden again.
		const string hiddenOutline = """
			<LayoutRoot>
			  <RootPanel Orientation="Horizontal">
			    <LayoutAnchorablePane><LayoutAnchorable Title="Script Catalog" ContentId="scriptCatalog" /></LayoutAnchorablePane>
			  </RootPanel>
			  <Hidden><LayoutAnchorable Title="Outline" ContentId="outline" /></Hidden>
			</LayoutRoot>
			""";

		CatalogSlotRewrite inSlot = CatalogSlotLayout.ReplaceCatalogWithOutline(hiddenOutline, "Outline");
		string back = CatalogSlotLayout.Restore(inSlot.Panels, inSlot.Undo!);
		XDocument backDocument = XDocument.Parse(back);

		CollectionAssert.AreEqual(new[] { StudioPaneIds.ScriptCatalog, StudioPaneIds.Outline }, Ids(back));
		Assert.AreEqual("Hidden", backDocument.Descendants("LayoutAnchorable").First(static element => (string?)element.Attribute("ContentId") == StudioPaneIds.Outline).Parent!.Name.LocalName);
	}

	[TestMethod]
	[DataRow("Vertical", false)]
	[DataRow("Vertical", true)]
	[DataRow("Horizontal", false)]
	[DataRow("Horizontal", true)]
	public void ACatalogBesideTheDocuments_ComesBackThere_AndTheDocumentsStayOnce(string direction, bool isFirst)
	{
		const string documents = "<LayoutDocumentPaneGroup><LayoutDocumentPane /></LayoutDocumentPaneGroup>";
		const string catalog = """<LayoutAnchorablePane DockHeight="150"><LayoutAnchorable Title="Script Catalog" ContentId="scriptCatalog" /></LayoutAnchorablePane>""";

		// The root panel has the same direction, or the other one, and does not get the catalog.
		string panels = $"""
			<LayoutRoot>
			  <RootPanel Orientation="Vertical">
			    <LayoutPanel Orientation="Horizontal">
			      <LayoutAnchorablePane DockWidth="250"><LayoutAnchorable Title="Outline" ContentId="outline" /></LayoutAnchorablePane>
			      <LayoutPanel Orientation="{direction}">{(isFirst ? catalog + documents : documents + catalog)}</LayoutPanel>
			    </LayoutPanel>
			  </RootPanel>
			</LayoutRoot>
			""";

		CatalogSlotRewrite changed = CatalogSlotLayout.ReplaceCatalogWithOutline(panels, "Outline");
		string restored = CatalogSlotLayout.Restore(changed.Panels, changed.Undo!);

		Assert.IsTrue(XNode.DeepEquals(XDocument.Parse(panels), XDocument.Parse(restored)), restored);
	}

	[TestMethod]
	public void ARestoredCatalog_WhosePlaceIsGone_IsHiddenNotLost()
	{
		CatalogSlotRewrite tabbed = CatalogSlotLayout.ReplaceCatalogWithOutline(CatalogPaneDesignTests.TwoGroupsLayout, "Outline");

		// The user closed Problems and the explorer too: nothing of the old place is left.
		string restored = CatalogSlotLayout.Restore("<LayoutRoot><RootPanel Orientation=\"Horizontal\" /></LayoutRoot>", tabbed.Undo!);

		CollectionAssert.AreEqual(new[] { StudioPaneIds.ScriptCatalog }, Ids(restored));
		Assert.AreEqual("Hidden", XDocument.Parse(restored).Descendants("LayoutAnchorable").Single().Parent!.Name.LocalName);
	}

	[TestMethod]
	public void ACatalogThatWasAlone_ComesBackToItsPlace_AlsoWhenAPaneOfAnExtensionCameOrWent()
	{
		const string Layout = """
			<LayoutRoot>
			  <RootPanel Orientation="Horizontal">
			    <LayoutPanel Orientation="Vertical">
			      <LayoutAnchorablePane><LayoutAnchorable ContentId="outline" /></LayoutAnchorablePane>
			      <LayoutAnchorablePane><LayoutAnchorable ContentId="scriptCatalog" /></LayoutAnchorablePane>
			    </LayoutPanel>
			  </RootPanel>
			</LayoutRoot>
			""";
		const string Outline = "<LayoutAnchorable ContentId=\"outline\" />";
		string withPane = Layout.Replace(Outline, Outline + "<LayoutAnchorable ContentId=\"ext:test.a/notes\" />");

		foreach ((string applied, string captured) in new[] { (Layout, withPane), (withPane, Layout) })
		{
			CatalogSlotUndo undo = CatalogSlotLayout.ReplaceCatalogWithOutline(applied, "Outline").Undo!;
			string dock = CatalogSlotLayout.ReplaceCatalogWithOutline(captured, "Outline").Panels;

			CollectionAssert.AreEqual(Ids(captured), Ids(CatalogSlotLayout.Restore(dock, undo)));
			Assert.IsFalse(CatalogSlotLayout.Restore(dock, undo).Contains("Hidden", StringComparison.Ordinal));
		}
	}

	[TestMethod]
	public void ACatalogInAColumnOfItsOwn_ComesBackThere()
	{
		const string Layout = """
			<LayoutRoot>
			  <RootPanel Orientation="Horizontal">
			    <LayoutAnchorablePaneGroup Orientation="Vertical" DockWidth="300">
			      <LayoutAnchorablePane><LayoutAnchorable ContentId="scriptCatalog" /></LayoutAnchorablePane>
			    </LayoutAnchorablePaneGroup>
			    <LayoutPanel Orientation="Vertical">
			      <LayoutAnchorablePane><LayoutAnchorable ContentId="outline" /></LayoutAnchorablePane>
			      <LayoutDocumentPaneGroup />
			    </LayoutPanel>
			  </RootPanel>
			</LayoutRoot>
			""";
		CatalogSlotRewrite changed = CatalogSlotLayout.ReplaceCatalogWithOutline(Layout, "Outline");

		Assert.IsFalse(changed.Panels.Contains("LayoutAnchorablePaneGroup", StringComparison.Ordinal));
		Assert.AreEqual(XDocument.Parse(Layout).ToString(), CatalogSlotLayout.Restore(changed.Panels, changed.Undo!));
	}

	[TestMethod]
	public void ACatalogThatIsHidden_ComesBackHidden_AndTheNeighborsOfOneThatIsShownKeepTheirPlace()
	{
		const string Hidden = """
			<LayoutRoot>
			  <RootPanel Orientation="Horizontal">
			    <LayoutAnchorablePane><LayoutAnchorable ContentId="outline" /></LayoutAnchorablePane>
			  </RootPanel>
			  <Hidden>
			    <LayoutAnchorable ContentId="problems" />
			    <LayoutAnchorable ContentId="scriptCatalog" />
			  </Hidden>
			</LayoutRoot>
			""";
		CatalogSlotRewrite changed = CatalogSlotLayout.ReplaceCatalogWithOutline(Hidden, "Outline");
		const string ProblemsShown = "<LayoutRoot><RootPanel><LayoutAnchorablePane><LayoutAnchorable ContentId=\"problems\" /></LayoutAnchorablePane></RootPanel><Hidden /></LayoutRoot>";

		StringAssert.Contains(XDocument.Parse(CatalogSlotLayout.Restore(ProblemsShown, changed.Undo!)).Descendants("Hidden").Single().ToString(), StudioPaneIds.ScriptCatalog);

		// The pane of an extension that waits beside the catalog goes back to the pane of the catalog.
		const string Waiting = """
			<LayoutRoot>
			  <RootPanel Orientation="Horizontal">
			    <LayoutAnchorablePane><LayoutAnchorable ContentId="outline" /></LayoutAnchorablePane>
			    <LayoutAnchorablePane Id="place"><LayoutAnchorable ContentId="scriptCatalog" /></LayoutAnchorablePane>
			  </RootPanel>
			  <Hidden>
			    <LayoutAnchorable ContentId="ext:test.a/notes#waiting" PreviousContainerId="place" PreviousContainerIndex="1" />
			  </Hidden>
			</LayoutRoot>
			""";

		changed = CatalogSlotLayout.ReplaceCatalogWithOutline(Waiting, "Outline");
		StringAssert.Contains(changed.Panels, "Id=\"place\"");
		StringAssert.Contains(changed.Panels, "PreviousContainerIndex=\"0\"", "It would be the first tab there.");
		Assert.AreEqual(XDocument.Parse(Waiting).ToString(), CatalogSlotLayout.Restore(changed.Panels, changed.Undo!));
	}

	[TestMethod]
	public void ALayoutThatHasNoCatalogOrIsNotReadable_IsLeftAlone()
	{
		const string withoutCatalog = "<LayoutRoot><LayoutAnchorable ContentId=\"outline\" Title=\"Outline\" /></LayoutRoot>";

		CatalogSlotRewrite same = CatalogSlotLayout.ReplaceCatalogWithOutline(withoutCatalog, "Outline");

		Assert.AreSame(withoutCatalog, same.Panels);
		Assert.IsNull(same.Undo);
		Assert.AreEqual("not xml", CatalogSlotLayout.ReplaceCatalogWithOutline("not xml", "Outline").Panels);
	}
}
