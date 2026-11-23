using IrisScript;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.ClassicScript.Building;

[TestClass]
public class NgScripterOptionsBuilderTests
{
	[TestMethod]
	public void Create_UsesTheFoldersOfTheWorkspace()
	{
		using var project = new NgProjectFixture();

		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(project.CreateWorkspace());

		Assert.AreEqual(project.EngineFolder, options.EngineDirectory);
		Assert.AreEqual(project.ScriptFolder, options.ScriptDirectory);
		Assert.AreEqual(Path.Combine(AppContext.BaseDirectory, "scripter_constants.txt"), options.ConstantsFilePath);
		Assert.IsNull(options.DeterministicSeed);
	}

	[TestMethod]
	public void Create_ConstantsFileShipsNextToTheCompiler()
	{
		using var project = new NgProjectFixture();

		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(project.CreateWorkspace());

		Assert.IsTrue(File.Exists(options.ConstantsFilePath), options.ConstantsFilePath);
	}

	[TestMethod]
	public void Create_NoWorkspacePluginsFolder_KeepsTheDefaultOfTheCompiler()
	{
		using var project = new NgProjectFixture();

		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(project.CreateWorkspace());

		Assert.AreEqual(IrisScriptCompilerOptions.ResolvePluginDirectory(project.EngineFolder), options.PluginDirectory);
	}

	[TestMethod]
	public void Create_WorkspacePluginsFolder_ReplacesTheDefault()
	{
		using var project = new NgProjectFixture();
		string plugins = Path.Combine(project.Root, "Plugins");

		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(project.CreateWorkspace() with { PluginsFolder = plugins });

		Assert.AreEqual(plugins, options.PluginDirectory);
	}

	[TestMethod]
	public void Create_BindingRoot_ScriptFolderIsTheBindingFolder()
	{
		using var project = new NgProjectFixture();

		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(project.CreateWorkspace(NgProjectFixture.CreateProfile("Classic")));

		Assert.AreEqual(Path.Combine(project.ScriptFolder, "Classic"), options.ScriptDirectory);
	}

	[TestMethod]
	public void Create_ProfileWithoutAClassicScriptBinding_UsesTheScriptFolder()
	{
		using var project = new NgProjectFixture();
		var profile = new ScriptEngineProfile(new("other"), [new LanguageBinding(new ScriptLanguageId("lua"), "Lua", [], [])], [], [], [], null);

		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(project.CreateWorkspace(profile));

		Assert.AreEqual(project.ScriptFolder, options.ScriptDirectory);
	}

	[TestMethod]
	public void Create_EnglishFileInTheScriptFolder_SelectsEnglishAsMainLanguage()
	{
		using var project = new NgProjectFixture();

		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(project.CreateWorkspace());

		Assert.AreEqual(MainLanguageSelector.FromText("English"), options.MainLanguage);
	}

	[TestMethod]
	public void Create_NoEnglishFile_LeavesTheMainLanguageToTheCompiler()
	{
		using var project = new NgProjectFixture();
		File.Delete(Path.Combine(project.ScriptFolder, "English.txt"));

		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(project.CreateWorkspace());

		Assert.IsNull(options.MainLanguage);
	}

	[TestMethod]
	public void Create_MainLanguageOption_WinsOverTheDefault()
	{
		using var project = new NgProjectFixture();

		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(project.CreateWorkspace(), new ClassicScriptOptions(MainLanguage: "French"));

		Assert.AreEqual(MainLanguageSelector.FromText("French"), options.MainLanguage);
	}

	[TestMethod]
	public void Create_RelativeConstantsFile_IsResolvedInTheProgramFolder()
	{
		using var project = new NgProjectFixture();
		ScriptWorkspace workspace = project.CreateWorkspace() with { Resources = new ScriptResourceLocator(@"C:\App") };

		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(workspace, new ClassicScriptOptions(ConstantsFile: "custom_constants.txt"));

		Assert.AreEqual(@"C:\App\custom_constants.txt", options.ConstantsFilePath);
	}

	[TestMethod]
	public void Create_RootedConstantsFile_IsUsedAsItIs()
	{
		using var project = new NgProjectFixture();

		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(project.CreateWorkspace(), new ClassicScriptOptions(ConstantsFile: @"D:\Data\constants.txt"));

		Assert.AreEqual(@"D:\Data\constants.txt", options.ConstantsFilePath);
	}
}
