using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests;

[TestClass]
public class ScriptWorkspaceTests
{
	[TestMethod]
	public void GetBindingRoot_CombinesTheScriptFolderWithTheBindingRoot()
	{
		ScriptWorkspace workspace = CreateWorkspace(@"C:\Projects\Level\Scripts");

		Assert.AreEqual(@"C:\Projects\Level\Scripts", workspace.GetBindingRoot(CreateBinding(".")));
		Assert.AreEqual(@"C:\Projects\Level\Scripts\Strings", workspace.GetBindingRoot(CreateBinding("Strings")));
		Assert.AreEqual(@"C:\Projects\Level\Scripts\Game\Core", workspace.GetBindingRoot(CreateBinding("Game/Core")));
	}

	[TestMethod]
	[DataRow("..")]
	[DataRow(@"..\Other")]
	[DataRow("Game/../../Other")]
	[DataRow(@"C:\Elsewhere")]
	[DataRow("/Elsewhere")]
	public void GetBindingRoot_RootThatEscapesTheScriptFolder_Throws(string rootFolder)
	{
		ScriptWorkspace workspace = CreateWorkspace(@"C:\Projects\Level\Scripts");

		Assert.ThrowsException<ArgumentException>(() => workspace.GetBindingRoot(CreateBinding(rootFolder)));
	}

	[TestMethod]
	public void GetBindingRoot_UsesTheSharedBindingRootHelper()
	{
		LanguageBinding binding = CreateBinding("./Game//Core/");
		ScriptWorkspace workspace = CreateWorkspace(@"C:\Projects\Level\Scripts");

		Assert.AreEqual(BindingRoot.GetFullPath(@"C:\Projects\Level\Scripts", "./Game//Core/"), workspace.GetBindingRoot(binding));
		Assert.AreEqual(@"C:\Projects\Level\Scripts\Game\Core", workspace.GetBindingRoot(binding));
	}

	[TestMethod]
	public void GetBindingRoot_OfALanguage_UsesTheFirstBindingOfThatLanguage()
	{
		var profile = new ScriptEngineProfile(new("test"), [CreateBinding("Strings"), CreateBinding("Other")], [], [], [], null);
		ScriptWorkspace workspace = CreateWorkspace(@"C:\Projects\Level\Scripts") with { Profile = profile };

		Assert.AreEqual(@"C:\Projects\Level\Scripts\Strings", workspace.GetBindingRoot(new ScriptLanguageId("fake")));
	}

	[TestMethod]
	public void GetBindingRoot_OfALanguageWithoutABinding_IsTheScriptFolder()
	{
		ScriptWorkspace workspace = CreateWorkspace(@"C:\Projects\Level\Scripts");

		Assert.AreEqual(@"C:\Projects\Level\Scripts", workspace.GetBindingRoot(new ScriptLanguageId("fake")));
	}

	[TestMethod]
	public void Workspace_CarriesNoGameVersion_OnlyTheNumberOfTheEngineVersion()
	{
		string[] names = typeof(ScriptWorkspace).GetProperties().Select(property => property.Name).Order().ToArray();

		CollectionAssert.AreEqual(new[] { "DefaultLanguageFile", "EngineExecutable", "EngineFolder", "EngineVersion", "MainScriptFile", "PluginsFolder", "Profile", "ProjectRoot", "Resources", "ScriptFolder" }, names);
	}

	private static ScriptWorkspace CreateWorkspace(string scriptFolder)
	{
		var profile = new ScriptEngineProfile(new("test"), [], [], [], [], null);

		return new(@"C:\Projects\Level", scriptFolder, @"C:\Games\Engine", profile, new ScriptResourceLocator(@"C:\App"));
	}

	private static LanguageBinding CreateBinding(string rootFolder)
		=> new(new ScriptLanguageId("fake"), rootFolder, [], []);
}
