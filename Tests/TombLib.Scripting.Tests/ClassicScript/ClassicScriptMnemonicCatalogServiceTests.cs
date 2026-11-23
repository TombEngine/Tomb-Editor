using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.ClassicScript.Compilers;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.ClassicScript.ReferenceData;
using TombLib.Scripting.Tests.ClassicScript.Building;

namespace TombLib.Scripting.Tests;

// The constants are the language service's (the constants file, then the plugin scripts of the project); these tests hold the TombIDE
// lookups over them: the lookups by name and by value, the plugin syntax and the refresh when a plugin script changes.
[TestClass]
public class ClassicScriptMnemonicCatalogServiceTests
{
	private const string PluginScript = "<START_CONSTANTS>\r\nPLUGIN_DEMO_FLAG:$40 ; Syntax: DemoCommand= {X}, {Y}\r\n<END>\r\n";

	private readonly ClassicScriptMnemonicCatalogService _service = new();

	private static ClassicScriptReferenceSource CreateSource(NgProjectFixture project, string pluginsFolder)
		=> new(() => NgScripterOptionsBuilder.Create(project.EngineFolder, project.ScriptFolder, pluginsFolder, AppContext.BaseDirectory), recheckInterval: TimeSpan.Zero);

	[TestMethod]
	public void ContainsFlag_KnownConstant_IsCaseInsensitive()
	{
		Assert.IsTrue(_service.ContainsFlag("ADD_BLOOD"));
		Assert.IsTrue(_service.ContainsFlag("add_blood"));
		Assert.IsFalse(_service.ContainsFlag("NOT_A_REAL_CONSTANT"));
		Assert.IsFalse(_service.ContainsFlag(" "));
		Assert.IsFalse(_service.ContainsFlag(null));
	}

	[TestMethod]
	public void ATr4Binding_HasNoTrngConstants_AndAnUnknownDialectCatalogIsNotAnError()
	{
		var tr4 = new ClassicScriptMnemonicCatalogService(ClassicScriptReferenceSource.Default, ClassicScriptDialect.Tr4);

		Assert.IsFalse(tr4.ContainsFlag("ADD_BLOOD"), "A constant of NG_Scripter's constants file is no constant of plain TR4 script.");
		Assert.IsTrue(_service.ContainsFlag("ADD_BLOOD"), "The TRNG dialect keeps them.");
		Assert.IsTrue(tr4.GetAllFlags().Count < _service.GetAllFlags().Count);
	}

	[TestMethod]
	public void GetAllFlags_ListsTheConstantsOfTheFileAndNoTrueOrFalse()
	{
		Assert.IsTrue(_service.GetAllFlags().Count > 1000);
		Assert.IsFalse(_service.ContainsFlag("TRUE"));
		Assert.IsFalse(_service.ContainsFlag("FALSE"));
	}

	[TestMethod]
	public void TryGetDecimalValue_ReadsTheValueOfTheConstant()
	{
		Assert.IsTrue(_service.TryGetDecimalValue("ADD_BLOOD", out int value));
		Assert.AreEqual(3, value);
		Assert.IsFalse(_service.TryGetDecimalValue("NOT_A_REAL_CONSTANT", out _));
	}

	[TestMethod]
	public void TryResolveFlagByValue_FindsTheFlagByDecimalOrHexValueAndPrefix()
	{
		Assert.IsTrue(_service.TryResolveFlagByValue("16", false, "AMMO_ADD", out string byDecimal));
		Assert.AreEqual("AMMO_ADD_GUN_SHELL", byDecimal);

		Assert.IsTrue(_service.TryResolveFlagByValue("$0010", true, "AMMO_ADD", out string byHex));
		Assert.AreEqual("AMMO_ADD_GUN_SHELL", byHex);

		Assert.IsFalse(_service.TryResolveFlagByValue("16", false, "NO_SUCH_PREFIX_", out _));
		Assert.IsFalse(_service.TryResolveFlagByValue(" ", false, null, out _));
	}

	[TestMethod]
	public void TryResolveFlagByValue_WritesTheHexValueAsTheCatalogDoes()
	{
		Assert.IsTrue(_service.TryResolveFlagByValue("$40000000", true, "GTD_", out string flag));
		Assert.AreEqual("GTD_IGNORE_HEIGHT", flag);
	}

	[TestMethod]
	public void TryGetDescription_ConstantWithARemark_ReturnsIt()
	{
		Assert.IsTrue(_service.TryGetDescription("ADD_BLOOD", out string description));
		Assert.IsFalse(string.IsNullOrWhiteSpace(description));
		Assert.IsFalse(_service.TryGetDescription("NOT_A_REAL_CONSTANT", out _));
	}

	[TestMethod]
	public void TryGetPluginSyntax_StandardConstant_HasNone()
		=> Assert.IsFalse(_service.TryGetPluginSyntax("ADD_BLOOD", out _));

	[TestMethod]
	public void PluginConstants_OfTheBindingSource_JoinTheConstantsAndGiveTheirSyntax()
	{
		using var project = new NgProjectFixture();
		string plugins = Path.Combine(project.Root, "Plugins");

		Directory.CreateDirectory(plugins);
		File.WriteAllText(Path.Combine(plugins, "Plugin_Demo.script"), PluginScript);

		var service = new ClassicScriptMnemonicCatalogService(CreateSource(project, plugins));

		Assert.IsTrue(service.ContainsFlag("PLUGIN_DEMO_FLAG"));
		Assert.IsTrue(service.TryGetDecimalValue("PLUGIN_DEMO_FLAG", out int value));
		Assert.AreEqual(64, value);
		Assert.IsTrue(service.TryGetPluginSyntax("PLUGIN_DEMO_FLAG", out string syntax));
		Assert.AreEqual("DemoCommand= {X}, {Y}", syntax);
		Assert.IsFalse(new ClassicScriptMnemonicCatalogService().ContainsFlag("PLUGIN_DEMO_FLAG"));
	}

	[TestMethod]
	public void PluginConstants_AScriptThatChanged_IsReadAgainOnTheNextCall()
	{
		using var project = new NgProjectFixture();
		string plugins = Path.Combine(project.Root, "Plugins");

		Directory.CreateDirectory(plugins);

		var service = new ClassicScriptMnemonicCatalogService(CreateSource(project, plugins));

		Assert.IsFalse(service.ContainsFlag("PLUGIN_DEMO_FLAG"));

		File.WriteAllText(Path.Combine(plugins, "Plugin_Demo.script"), PluginScript);

		Assert.IsTrue(service.ContainsFlag("PLUGIN_DEMO_FLAG"));
	}

	[TestMethod]
	public void Reload_ReadsTheEnvironmentAgainAndChangesTheVersion()
	{
		int before = ClassicScriptMnemonicCatalogService.CurrentSnapshotVersion;

		_service.Reload();

		Assert.AreNotEqual(before, ClassicScriptMnemonicCatalogService.CurrentSnapshotVersion);
	}

	[TestMethod]
	public void Reload_WithAPluginFolder_ReadsThePluginScriptsOfThatFolderIntoTheDefaultSource()
	{
		string plugins = Path.Combine(Path.GetTempPath(), "TombLibScriptingTests", Path.GetRandomFileName());

		Directory.CreateDirectory(plugins);

		try
		{
			File.WriteAllText(Path.Combine(plugins, "Plugin_Demo.script"), PluginScript);

			_service.Reload(plugins);

			Assert.IsTrue(_service.ContainsFlag("PLUGIN_DEMO_FLAG"));
		}
		finally
		{
			Directory.Delete(plugins, recursive: true);

			// Back to the folder the application synchronizes the plugin scripts into.
			_service.Reload(ClassicScriptCompilerPaths.Default.InternalNGCDirectory);
		}
	}
}
