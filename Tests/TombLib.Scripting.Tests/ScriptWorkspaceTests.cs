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
		Assert.AreEqual(@"C:\Projects\Level", workspace.GetBindingRoot(CreateBinding("..")));
	}

	[TestMethod]
	public void Workspace_CarriesNoGameVersion()
	{
		string[] names = typeof(ScriptWorkspace).GetProperties().Select(property => property.Name).Order().ToArray();

		CollectionAssert.AreEqual(new[] { "EngineFolder", "Profile", "ProjectRoot", "Resources", "ScriptFolder" }, names);
	}

	private static ScriptWorkspace CreateWorkspace(string scriptFolder)
	{
		var profile = new ScriptEngineProfile(new("test"), [], [], [], [], null);

		return new(@"C:\Projects\Level", scriptFolder, @"C:\Games\Engine", profile, new ScriptResourceLocator(@"C:\App"));
	}

	private static LanguageBinding CreateBinding(string rootFolder)
		=> new(new ScriptLanguageId("fake"), rootFolder, [], []);
}
