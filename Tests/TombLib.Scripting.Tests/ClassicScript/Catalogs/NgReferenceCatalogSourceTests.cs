using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TombLib.Scripting.Catalogs;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Catalogs;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Tests.ClassicScript.Building;

namespace TombLib.Scripting.Tests.ClassicScript.Catalogs;

// The rows and the columns are the language service's (its own tests hold them); these tests hold the mapping to the typed catalogs of the
// application and the data of the project that the source reads: the plugin constants and Objects.h.
[TestClass]
public class NgReferenceCatalogSourceTests
{
	private static NgReferenceCatalogSource CreateSource(NgProjectFixture project, ClassicScriptDialect dialect, string? pluginsFolder = null)
	{
		var binding = new LanguageBinding(ClassicScriptIds.Language, ".", ["*.txt"], []);
		var profile = new ScriptEngineProfile(new("trng"), [binding], [], [], [], null);
		var workspace = new ScriptWorkspace(project.Root, project.ScriptFolder, project.EngineFolder, profile, new ScriptResourceLocator(AppContext.BaseDirectory))
		{
			PluginsFolder = pluginsFolder
		};

		return NgReferenceCatalogSource.Create(LanguageBindingContext.Create(workspace, binding, new ClassicScriptOptions(dialect), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance));
	}

	[TestMethod]
	public void GetCatalogs_Trng_ListsTheTenCategoriesWithTheirColumnMetadata()
	{
		using var project = new NgProjectFixture();

		IReadOnlyList<ScriptCatalog> catalogs = CreateSource(project, ClassicScriptDialect.Trng).GetCatalogs();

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

		string[] ids = [.. CreateSource(project, ClassicScriptDialect.Tr4).GetCatalogs().Select(catalog => catalog.Id)];

		CollectionAssert.AreEqual(new[] { "ocbList", "oldCommandsList", "soundIndices", "moveableSlotIndices", "staticObjectIndices" }, ids);
	}

	[TestMethod]
	public void GetCatalogs_RowsKeepTheCommandNameDisplayRule()
	{
		using var project = new NgProjectFixture();
		IReadOnlyList<ScriptCatalog> catalogs = CreateSource(project, ClassicScriptDialect.Trng).GetCatalogs();
		string[] oldNames = [.. catalogs.Single(catalog => catalog.Id == "oldCommandsList").Rows.Select(row => row.Values[0])];
		string[] newNames = [.. catalogs.Single(catalog => catalog.Id == "newCommandsList").Rows.Select(row => row.Values[0])];

		Assert.IsTrue(oldNames.Contains("[Level]"));
		Assert.IsTrue(oldNames.Contains("Legend="));
		Assert.IsTrue(oldNames.Contains("Unknown"));
		Assert.IsTrue(newNames.Contains("#DEFINE"));
		Assert.IsTrue(newNames.Contains("AddEffect="));
		Assert.IsNotNull(catalogs.Single(catalog => catalog.Id == "oldCommandsList").Rows.Single(row => row.Values[0] == "Legend=").Description);
	}

	[TestMethod]
	public void GetCatalogs_PluginConstantsJoinTheMnemonics_AndTheSlotsAreThoseOfTheProject()
	{
		using var project = new NgProjectFixture();
		string plugins = Path.Combine(project.Root, "Plugins");

		Directory.CreateDirectory(plugins);
		File.WriteAllText(Path.Combine(plugins, "Plugin_Demo.script"), "<START_CONSTANTS>\r\nPLUGIN_DEMO_FLAG:$40 ; Demo remark\r\n<END>\r\n");
		File.WriteAllText(Path.Combine(project.EngineFolder, "Objects.h"), "enum object_types {\r\n\tLARA,\r\n\tMY_SLOT,\r\n\tNUMBER_OBJECTS\r\n};\r\n");

		IReadOnlyList<ScriptCatalog> catalogs = CreateSource(project, ClassicScriptDialect.Trng, plugins).GetCatalogs();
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

		NgReferenceCatalogSource source = CreateSource(project, ClassicScriptDialect.Trng, plugins);

		Assert.IsFalse(source.GetCatalogs()[0].Rows.Any(row => row.Values[2] == "PLUGIN_DEMO_FLAG"));

		File.WriteAllText(Path.Combine(plugins, "Plugin_Demo.script"), "<START_CONSTANTS>\r\nPLUGIN_DEMO_FLAG:$40\r\n<END>\r\n");

		Assert.IsTrue(source.GetCatalogs()[0].Rows.Any(row => row.Values[2] == "PLUGIN_DEMO_FLAG"));
	}
}
