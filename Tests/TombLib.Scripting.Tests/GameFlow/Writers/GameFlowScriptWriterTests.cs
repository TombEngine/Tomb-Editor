using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.GameFlowScript.Writers;
using TombLib.Scripting.Tests.Editing;

namespace TombLib.Scripting.Tests.GameFlow.Writers;

[TestClass]
public class GameFlowScriptWriterTests
{
	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Project\Script\Script.txt");

	private static string RenameLevel(string text, string oldName, string newName)
		=> WorkspaceEditText.Apply(text, new GameFlowScriptWriter().RenameLevelScript(s_uri, new StringTextSnapshot(text), oldName, newName));

	private static string RenameString(string text, string oldName, string newName)
		=> WorkspaceEditText.Apply(text, new GameFlowScriptWriter().RenameLanguageString(s_uri, new StringTextSnapshot(text), oldName, newName));

	[TestMethod]
	public void RenameLevelScript_RenamesTheLevelValue()
		=> Assert.AreEqual("LEVEL: Caves2\r\n  GAME: x\r\n", RenameLevel("LEVEL: Caves\r\n  GAME: x\r\n", "Caves", "Caves2"));

	[TestMethod]
	public void RenameLevelScript_KeepsTheTrailingComment()
		=> Assert.AreEqual("LEVEL: Caves2 // first level\r\n", RenameLevel("LEVEL: Caves // first level\r\n", "Caves", "Caves2"));

	[TestMethod]
	public void RenameLevelScript_OnlyTheFirstMatchingLevelChanges()
		=> Assert.AreEqual("LEVEL: New\r\nLEVEL: Same\r\n", RenameLevel("LEVEL: Same\r\nLEVEL: Same\r\n", "Same", "New"));

	[TestMethod]
	public void RenameLevelScript_NoMatch_ReturnsNull()
		=> Assert.IsNull(new GameFlowScriptWriter().RenameLevelScript(s_uri, new StringTextSnapshot("LEVEL: Caves\r\n"), "Missing", "New"));

	[TestMethod]
	public void RenameLanguageString_PreservesLeadingIndentation()
		=> Assert.AreEqual("MY_LEVEL\r\n  NewString\r\n", RenameString("MY_LEVEL\r\n  MyString\r\n", "MyString", "NewString"));

	[TestMethod]
	public void RenameLanguageString_NoMatchingLine_ReturnsNull()
		=> Assert.IsNull(new GameFlowScriptWriter().RenameLanguageString(s_uri, new StringTextSnapshot("MY_LEVEL\r\n  MyString\r\n"), "Missing", "NewString"));

	[TestMethod]
	public void AddLevelName_FreeSlot_ReplacesTheFirstSlotLine()
	{
		const string text = "First\r\nEMPTY STRING SLOT 1\r\nEMPTY STRING SLOT 2\r\n";

		string result = WorkspaceEditText.Apply(text, new GameFlowScriptWriter().AddLevelName(s_uri, new StringTextSnapshot(text), "Caves"));

		Assert.AreEqual("First\r\nCaves\r\nEMPTY STRING SLOT 2\r\n", result);
	}

	[TestMethod]
	public void AddLevelName_NoFreeSlot_ReturnsNull()
		=> Assert.IsNull(new GameFlowScriptWriter().AddLevelName(s_uri, new StringTextSnapshot("First\r\nSecond\r\n"), "Caves"));
}
