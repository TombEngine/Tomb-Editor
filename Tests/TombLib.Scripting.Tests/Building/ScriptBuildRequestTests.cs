using TombLib.Scripting.Building;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Tests.Building;

[TestClass]
public class ScriptBuildRequestTests
{
	private static readonly BuilderBinding s_builder = new(new ScriptBuilderId("ngScripter"), ["Script.txt"]);

	[TestMethod]
	public void Request_ByDefault_IsACommandBuildWithoutASavedFile()
	{
		var request = new ScriptBuildRequest(s_builder);

		Assert.AreEqual(ScriptBuildTrigger.Command, request.Trigger);
		Assert.IsNull(request.SavedFilePath);
	}

	[TestMethod]
	public void Request_BuildOnSave_CarriesTheSavedFile()
	{
		var request = new ScriptBuildRequest(s_builder, ScriptBuildTrigger.Save, @"C:\Projects\Level\Script\Script.txt");

		Assert.AreEqual(ScriptBuildTrigger.Save, request.Trigger);
		Assert.AreEqual(@"C:\Projects\Level\Script\Script.txt", request.SavedFilePath);
	}

	[TestMethod]
	public void Request_DoesNotRepeatTheWorkspaceOfItsBuilder()
	{
		string[] names = typeof(ScriptBuildRequest).GetProperties().Select(property => property.Name).Order().ToArray();

		CollectionAssert.AreEqual(new[] { "Builder", "SavedFilePath", "Trigger" }, names);
	}
}
