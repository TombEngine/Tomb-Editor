using DarkUI.WPF.Extensions;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Scripting.Catalogs;
using ScriptCatalogModel = TombLib.Scripting.Catalogs.ScriptCatalog;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The look of the Script Catalog of the owner's first feedback: the name leads and the number follows, the hidden columns have short labels, and a language without a
/// catalog gives its slot to the Outline.
/// </summary>
[TestClass]
public class CatalogPaneDesignTests
{
	private static CatalogCategory CreateCategory(params ScriptCatalogColumn[] columns)
		=> new(new ScriptCatalogModel("test", "Test", columns, columns[0].Id, hasDescriptions: false, rows: []), []);

	[TestMethod]
	public void TheNameColumnIsFirstAndTheNumbersFollowIt_WhateverOrderTheCatalogListsThem()
	{
		CatalogCategory category = CreateCategory(
			new ScriptCatalogColumn("decimal", "Decimal Value", ScriptCatalogColumnKind.Number, 1),
			new ScriptCatalogColumn("hex", "Hexadecimal Value", ScriptCatalogColumnKind.Number, 2),
			new ScriptCatalogColumn("note", "Note", ScriptCatalogColumnKind.ShortText, 3),
			new ScriptCatalogColumn("macro", "Macro", ScriptCatalogColumnKind.Identity, 0));

		IReadOnlyList<CatalogGridColumn> columns = CatalogGridColumns.Create(category, includeLongText: false);

		CollectionAssert.AreEqual(new[] { "Macro", "Decimal Value", "Hexadecimal Value", "Note" }, columns.Select(static column => column.Column.Header.ToString()).ToArray());
		CollectionAssert.AreEqual(new[] { 3, 0, 1, 2 }, columns.Select(static column => column.Index).ToArray(), "A value is still read at its place in the row.");
	}

	[TestMethod]
	public void ANumberColumnHasAShortLabelForTheDetailsOfARow_AndAnyOtherColumnUsesItsHeader()
	{
		CatalogCategory category = CreateCategory(
			new ScriptCatalogColumn("macro", "Macro", ScriptCatalogColumnKind.Identity, 0),
			new ScriptCatalogColumn("decimal", "Decimal Value", ScriptCatalogColumnKind.Number, 1),
			new ScriptCatalogColumn("hex", "Hexadecimal Value", ScriptCatalogColumnKind.Number, 2),
			new ScriptCatalogColumn("sounds", "Sounds", ScriptCatalogColumnKind.ShortText, 3));

		DataGridColumn[] columns = [.. CatalogGridColumns.Create(category, includeLongText: false).Select(static column => column.Column)];

		var hex = new HiddenColumnValue("Hexadecimal Value", "$FFFF", columns[2]);
		var decimalValue = new HiddenColumnValue("Decimal Value", "-1", columns[1]);
		var sounds = new HiddenColumnValue("Sounds", "1, 2", columns[3]);

		Assert.AreEqual("Hex", hex.ShortHeader);
		Assert.AreEqual("Dec", decimalValue.ShortHeader);
		Assert.AreEqual("Sounds", sounds.ShortHeader);
		Assert.AreEqual("Sounds", new HiddenColumnValue("Sounds", "x").ShortHeader);
	}

	private const string TwoGroupsLayout = """
		<LayoutRoot>
		  <RootPanel Orientation="Horizontal">
		    <LayoutAnchorablePane DockWidth="320">
		      <LayoutAnchorable Title="File Explorer" ContentId="explorer" />
		      <LayoutAnchorable Title="Outline" ContentId="outline" />
		    </LayoutAnchorablePane>
		    <LayoutAnchorablePane DockHeight="200">
		      <LayoutAnchorable Title="Script Catalog" ContentId="scriptCatalog" />
		      <LayoutAnchorable Title="Problems" ContentId="problems" />
		    </LayoutAnchorablePane>
		  </RootPanel>
		</LayoutRoot>
		""";

	[TestMethod]
	public void ALayoutWithoutACatalog_ShowsTheOutlineInTheSlotOfTheCatalog_AndOnceOnly()
	{
		string changed = CatalogSlotLayout.ReplaceCatalogWithOutline(TwoGroupsLayout, "Outline");
		string[] ids = [.. System.Xml.Linq.XDocument.Parse(changed).Descendants("LayoutAnchorable").Select(static element => (string)element.Attribute("ContentId")!)];

		CollectionAssert.AreEqual(new[] { "explorer", StudioPaneIds.Outline, "problems" }, ids, "The Outline stands where the catalog stood and is nowhere else.");
		Assert.IsFalse(changed.Contains(StudioPaneIds.ScriptCatalog, System.StringComparison.Ordinal));
	}

	[TestMethod]
	public void ALayoutThatHasNoCatalogOrIsNotReadable_IsLeftAlone()
	{
		const string withoutCatalog = "<LayoutRoot><LayoutAnchorable ContentId=\"outline\" Title=\"Outline\" /></LayoutRoot>";

		Assert.AreSame(withoutCatalog, CatalogSlotLayout.ReplaceCatalogWithOutline(withoutCatalog, "Outline"));
		Assert.AreEqual("not xml", CatalogSlotLayout.ReplaceCatalogWithOutline("not xml", "Outline"));
	}
}
