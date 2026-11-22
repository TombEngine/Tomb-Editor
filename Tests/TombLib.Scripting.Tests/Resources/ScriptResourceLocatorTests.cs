using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.Resources;

[TestClass]
public class ScriptResourceLocatorTests
{
	private const string ProgramDirectory = @"C:\Program\TombIDE";

	[TestMethod]
	public void GetPath_KeepsTheCurrentContentFolderLayout()
	{
		var locator = new ScriptResourceLocator(ProgramDirectory);

		string descriptions = locator.GetPath(ScriptResourceArea.Resources, "ClassicScript", "Descriptions");
		string grammars = locator.GetPath(ScriptResourceArea.Configs, "TextEditors", "Grammars");
		string server = locator.GetPath(ScriptResourceArea.Tools, "LuaLS", "bin", "lua-language-server.exe");

		Assert.AreEqual(ProgramDirectory, locator.ProgramDirectory);
		Assert.AreEqual(@"C:\Program\TombIDE\Resources\ClassicScript\Descriptions", descriptions);
		Assert.AreEqual(@"C:\Program\TombIDE\Configs\TextEditors\Grammars", grammars);
		Assert.AreEqual(@"C:\Program\TombIDE\TIDE\LuaLS\bin\lua-language-server.exe", server);
	}

	[TestMethod]
	public void GetPath_NoSegments_ReturnsTheAreaFolder()
		=> Assert.AreEqual(@"C:\Program\TombIDE\Configs", new ScriptResourceLocator(ProgramDirectory).GetPath(ScriptResourceArea.Configs));

	[TestMethod]
	public void GetPath_UnknownArea_Throws()
		=> Assert.ThrowsException<ArgumentOutOfRangeException>(() => new ScriptResourceLocator(ProgramDirectory).GetPath((ScriptResourceArea)99));

	[TestMethod]
	public void ScriptResourceFile_ResolvesSlashSeparatedPaths()
	{
		var file = new ScriptResourceFile(ScriptResourceArea.Resources, "ClassicScript/Commands.json");

		Assert.AreEqual(@"C:\Program\TombIDE\Resources\ClassicScript\Commands.json", file.Resolve(new ScriptResourceLocator(ProgramDirectory)));
	}

	[TestMethod]
	[DataRow(@"ClassicScript\Commands.json")]
	[DataRow(@"ClassicScript\/Commands.json")]
	[DataRow("/ClassicScript//Commands.json")]
	public void ScriptResourceFile_ResolvesBackslashAndRepeatedSeparatorsTheSameWay(string relativePath)
	{
		var file = new ScriptResourceFile(ScriptResourceArea.Resources, relativePath);

		Assert.AreEqual(@"C:\Program\TombIDE\Resources\ClassicScript\Commands.json", file.Resolve(new ScriptResourceLocator(ProgramDirectory)));
	}
}
