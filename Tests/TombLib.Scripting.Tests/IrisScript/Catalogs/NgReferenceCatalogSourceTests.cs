using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TombLib.Scripting.Catalogs;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Catalogs;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Tests.IrisScript.Building;

namespace TombLib.Scripting.Tests.IrisScript.Catalogs;

// The rows and the columns are the language service's (its own tests hold them); these tests hold the mapping to the typed catalogs of the
// application and the data of the project that the source reads: the plugin constants and Objects.h.
[TestClass]
public class NgReferenceCatalogSourceTests
{
	private static NgReferenceCatalogSource CreateSource(NgProjectFixture project, IrisScriptDialect dialect, string? pluginsFolder = null, IrisScriptLabels? labels = null)
	{
		var binding = new LanguageBinding(IrisScriptIds.Language, ".", ["*.txt"], []);
		var profile = new ScriptEngineProfile(new("trng"), [binding], [], [], [], null);
		var workspace = new ScriptWorkspace(project.Root, project.ScriptFolder, project.EngineFolder, profile, new ScriptResourceLocator(AppContext.BaseDirectory))
		{
			PluginsFolder = pluginsFolder
		};

		return NgReferenceCatalogSource.Create(LanguageBindingContext.Create(workspace, binding, new IrisScriptOptions(dialect), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance), labels);
	}

	private const string StockSlots = "enum object_types {\r\n\tLARA,\r\n\tLOCUST_EMITTER,\r\n\tKAYAK,\r\n\tMINE_CART,\r\n\tNEW_SLOT5,\r\n\tNUMBER_OBJECTS\r\n};\r\n";

	// A program folder with the header of the virtual game engine of NG Center, where TombIDE ships it.
	private static string CreateProgramFolder(string root)
	{
		string vge = Path.Combine(root, "Program", "TIDE", "NGC", "VGE");

		_ = Directory.CreateDirectory(vge);
		File.WriteAllText(Path.Combine(vge, "Objects.h"), StockSlots);

		return Path.Combine(root, "Program");
	}

	private static string[] MoveableSlotsOf(NgReferenceCatalogSource source)
		=> [.. source.GetCatalogs().Single(catalog => catalog.Id == "moveableSlotIndices").Rows.Select(static row => row.Values[2])];

	// Parity recheck P9: the compiler reads the Objects.h of the program (TIDE\NGC\VGE) when the project has none, so the catalog and the completion list the same slots.
	[TestMethod]
	public void GetCatalogs_WithoutAnObjectsHeaderInTheProject_ListsTheSlotsOfTheStockHeaderOfTheProgram_AndTheHeaderOfTheProjectWins()
	{
		using var project = new NgProjectFixture();

		string program = CreateProgramFolder(project.Root);

		// The stock TRNG preset has no Objects.h in its Engine folder; the fixture makes an empty one.
		File.Delete(Path.Combine(project.EngineFolder, "Objects.h"));

		var binding = new LanguageBinding(IrisScriptIds.Language, ".", ["*.txt"], []);
		var profile = new ScriptEngineProfile(new("trng"), [binding], [], [], [], null);
		var workspace = new ScriptWorkspace(project.Root, project.ScriptFolder, project.EngineFolder, profile, new ScriptResourceLocator(program));
		var source = NgReferenceCatalogSource.Create(LanguageBindingContext.Create(workspace, binding, new IrisScriptOptions(IrisScriptDialect.Trng), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance));

		string[] stock = MoveableSlotsOf(source);

		CollectionAssert.IsSubsetOf(new[] { "LOCUST_EMITTER", "KAYAK", "MINE_CART", "NEW_SLOT5" }, stock);

		File.WriteAllText(Path.Combine(project.EngineFolder, "Objects.h"), "enum object_types {\r\n\tLARA,\r\n\tMY_SLOT,\r\n\tNUMBER_OBJECTS\r\n};\r\n");

		string[] own = MoveableSlotsOf(source);

		CollectionAssert.Contains(own, "MY_SLOT");
		CollectionAssert.DoesNotContain(own, "KAYAK", "The header of the project replaces the stock one, it does not add to it.");
	}

	[TestMethod]
	public void TheDefaultSource_ReadsTheStockHeaderOfTheProgramToo()
	{
		using var project = new NgProjectFixture();

		string program = CreateProgramFolder(project.Root);
		var options = TombLib.Scripting.IrisScript.ReferenceData.IrisScriptReferenceSource.CreateDefaultOptions(program, string.Empty);

		Assert.AreEqual(Path.Combine(program, "TIDE", "NGC", "VGE", "Objects.h"), options.DefaultObjectsHeaderPath);
		Assert.IsNull(TombLib.Scripting.IrisScript.ReferenceData.IrisScriptReferenceSource.CreateDefaultOptions(Path.Combine(project.Root, "Nowhere"), string.Empty).DefaultObjectsHeaderPath, "A program folder without the header names none.");
	}

	[TestMethod]
	public void GetCatalogs_Trng_ListsTheTenCategoriesWithTheirColumnMetadata()
	{
		using var project = new NgProjectFixture();

		IReadOnlyList<ScriptCatalog> catalogs = CreateSource(project, IrisScriptDialect.Trng).GetCatalogs();

		CollectionAssert.AreEqual(
			new[] { "mnemonicConstants", "enemyDamageValues", "keyboardScancodes", "ocbList", "oldCommandsList", "newCommandsList", "soundIndices", "moveableSlotIndices", "staticObjectIndices", "variablePlaceholders" },
			catalogs.Select(catalog => catalog.Id).ToArray());

		ScriptCatalog mnemonics = catalogs[0];

		Assert.AreEqual("Mnemonic Constants", mnemonics.Title);
		Assert.AreEqual("macro", mnemonics.CopyColumnId);
		Assert.IsTrue(mnemonics.HasDescriptions);
		CollectionAssert.AreEqual(new[] { "decimal", "hex", "macro" }, mnemonics.Columns.Select(column => column.Id).ToArray());
		Assert.AreEqual(new ScriptCatalogColumn("macro", "Macro", ScriptCatalogColumnKind.Identity, 0), mnemonics.Columns[2]);
		Assert.AreEqual(ScriptCatalogColumnKind.LongText, catalogs[1].Columns[2].Kind);
		Assert.IsTrue(catalogs.All(catalog => catalog.Rows.All(row => row.Values.Count == catalog.Columns.Count)));
	}

	[TestMethod]
	public void GetCatalogs_Tr4_ListsOnlyTheCategoriesOfTheDialect()
	{
		using var project = new NgProjectFixture();

		string[] ids = [.. CreateSource(project, IrisScriptDialect.Tr4).GetCatalogs().Select(catalog => catalog.Id)];

		CollectionAssert.AreEqual(new[] { "ocbList", "oldCommandsList", "soundIndices", "moveableSlotIndices", "staticObjectIndices" }, ids);
	}

	[TestMethod]
	public void GetCatalogs_RowsKeepTheCommandNameDisplayRule()
	{
		using var project = new NgProjectFixture();
		IReadOnlyList<ScriptCatalog> catalogs = CreateSource(project, IrisScriptDialect.Trng).GetCatalogs();
		string[] oldNames = [.. catalogs.Single(catalog => catalog.Id == "oldCommandsList").Rows.Select(row => row.Values[0])];
		string[] newNames = [.. catalogs.Single(catalog => catalog.Id == "newCommandsList").Rows.Select(row => row.Values[0])];

		Assert.IsTrue(oldNames.Contains("[Level]"));
		Assert.IsTrue(oldNames.Contains("Legend="));
		Assert.IsTrue(oldNames.Contains("Unknown"));
		Assert.IsTrue(newNames.Contains("#DEFINE"));
		Assert.IsTrue(newNames.Contains("AddEffect="));
		Assert.IsNotNull(catalogs.Single(catalog => catalog.Id == "oldCommandsList").Rows.Single(row => row.Values[0] == "Legend=").Description);
		Assert.IsFalse(catalogs.Single(catalog => catalog.Id == "oldCommandsList").Rows.Single(row => row.Values[0] == "Legend=").IsDescriptionDerived);
	}

	[TestMethod]
	public void GetCatalogs_VariablePlaceholders_ShowTheTextFirstAndTheCodeNextToIt_InTheOrderOfTheSource()
	{
		using var project = new NgProjectFixture();

		ScriptCatalog placeholders = CreateSource(project, IrisScriptDialect.Trng).GetCatalogs().Single(catalog => catalog.Id == "variablePlaceholders");

		Assert.AreEqual("Description", placeholders.Columns[0].Header);
		Assert.AreEqual(ScriptCatalogColumnKind.Identity, placeholders.Columns[0].Kind);
		Assert.AreEqual("Variable", placeholders.Columns[1].Header);
		Assert.AreEqual("variable", placeholders.CopyColumnId, "A copy gives the code, which is what a script writes.");
		Assert.IsTrue(placeholders.Columns.Any(column => column.Id == placeholders.CopyColumnId));
		CollectionAssert.AreEqual(new[] { "Text1", "#0020" }, placeholders.Rows[0].Values.ToArray(), "The first entry of scripter_constants.txt.");
		Assert.IsTrue(placeholders.Rows.All(row => row.Values.Count == 2 && row.Values[1].StartsWith('#')));
	}

	[TestMethod]
	public void GetCatalogs_VariablePlaceholders_DescribeEachEntryByItsCode_AndOtherRowsKeepTheirOwnDescription()
	{
		using var project = new NgProjectFixture();

		IReadOnlyList<ScriptCatalog> catalogs = CreateSource(project, IrisScriptDialect.Trng).GetCatalogs();
		ScriptCatalog placeholders = catalogs.Single(catalog => catalog.Id == "variablePlaceholders");

		Assert.IsTrue(placeholders.HasDescriptions);
		Assert.AreEqual("Variable placeholder Text1. Its code is #0020: a script writes the code where it uses the placeholder.", placeholders.Rows[0].Description);
		Assert.IsTrue(placeholders.Rows.All(row => row.Description is { } text && text.Contains(row.Values[0], StringComparison.Ordinal) && text.Contains(row.Values[1], StringComparison.Ordinal)));
		Assert.IsTrue(placeholders.Rows.All(static row => row.IsDescriptionDerived), "The text is made from the labels, so a search leaves it out.");

		// A catalog of another kind is not touched.
		Assert.IsNotNull(catalogs.Single(catalog => catalog.Id == "oldCommandsList").Rows.Single(row => row.Values[0] == "Legend=").Description);
		Assert.IsFalse(catalogs.Single(catalog => catalog.Id == "oldCommandsList").Rows.Single(row => row.Values[0] == "Legend=").IsDescriptionDerived);
		Assert.IsNull(catalogs.Single(catalog => catalog.Id == "keyboardScancodes").Rows[0].Description);
	}

	[TestMethod]
	public void GetCatalogs_VariablePlaceholders_UseTheFormatOfTheLabels()
	{
		using var project = new NgProjectFixture();
		var labels = new IrisScriptLabels { VariablePlaceholderDescriptionFormat = "Platzhalter {0} ({1})" };

		ScriptCatalog placeholders = CreateSource(project, IrisScriptDialect.Trng, labels: labels).GetCatalogs().Single(catalog => catalog.Id == "variablePlaceholders");

		Assert.AreEqual("Platzhalter Text1 (#0020)", placeholders.Rows[0].Description);
		Assert.ThrowsException<ArgumentException>(() => new IrisScriptLabels { VariablePlaceholderDescriptionFormat = "Platzhalter {0}" });
	}

	[TestMethod]
	public void GetCatalogs_PluginConstantsJoinTheMnemonics_AndTheSlotsAreThoseOfTheProject()
	{
		using var project = new NgProjectFixture();
		string plugins = Path.Combine(project.Root, "Plugins");

		Directory.CreateDirectory(plugins);
		File.WriteAllText(Path.Combine(plugins, "Plugin_Demo.script"), "<START_CONSTANTS>\r\nPLUGIN_DEMO_FLAG:$40 ; Demo remark\r\n<END>\r\n");
		File.WriteAllText(Path.Combine(project.EngineFolder, "Objects.h"), "enum object_types {\r\n\tLARA,\r\n\tMY_SLOT,\r\n\tNUMBER_OBJECTS\r\n};\r\n");

		IReadOnlyList<ScriptCatalog> catalogs = CreateSource(project, IrisScriptDialect.Trng, plugins).GetCatalogs();
		ScriptCatalogRow plugin = catalogs[0].Rows.Single(row => row.Values[2] == "PLUGIN_DEMO_FLAG");

		Assert.AreEqual("64", plugin.Values[0]);
		Assert.AreEqual("$0040", plugin.Values[1]);
		Assert.AreEqual("Demo remark", plugin.Description);
		Assert.IsTrue(catalogs.Single(catalog => catalog.Id == "moveableSlotIndices").Rows.Any(row => row.Values[2] == "MY_SLOT"));
	}

	[TestMethod]
	public void GetCatalogs_APluginScriptThatChanged_IsReadAgain()
	{
		using var project = new NgProjectFixture();
		string plugins = Path.Combine(project.Root, "Plugins");

		Directory.CreateDirectory(plugins);

		NgReferenceCatalogSource source = CreateSource(project, IrisScriptDialect.Trng, plugins);

		Assert.IsFalse(source.GetCatalogs()[0].Rows.Any(row => row.Values[2] == "PLUGIN_DEMO_FLAG"));

		File.WriteAllText(Path.Combine(plugins, "Plugin_Demo.script"), "<START_CONSTANTS>\r\nPLUGIN_DEMO_FLAG:$40\r\n<END>\r\n");

		Assert.IsTrue(source.GetCatalogs()[0].Rows.Any(row => row.Values[2] == "PLUGIN_DEMO_FLAG"));
	}
}
