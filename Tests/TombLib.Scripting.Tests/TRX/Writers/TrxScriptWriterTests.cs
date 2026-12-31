using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.Tests.Editing;
using TombLib.Scripting.TRX.Writers;

namespace TombLib.Scripting.Tests.TRX.Writers;

[TestClass]
public class TrxScriptWriterTests
{
	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Project\gameflow.json5");

	private static string Rename(string text, string oldName, string newName)
		=> WorkspaceEditText.Apply(text, new TrxScriptWriter().RenameLevelScript(s_uri, new StringTextSnapshot(text), oldName, newName));

	[TestMethod]
	public void RenameLevelScript_RenamesTheTitleValue()
		=> Assert.AreEqual("\"title\": \"NewLevel\",\r\n", Rename("\"title\": \"MyLevel\",\r\n", "MyLevel", "NewLevel"));

	[TestMethod]
	public void RenameLevelScript_KeepsIndentationAndTheTrailingComment()
		=> Assert.AreEqual("\t\t\"title\": \"NewLevel\", // caves\r\n", Rename("\t\t\"title\": \"MyLevel\", // caves\r\n", "MyLevel", "NewLevel"));

	[TestMethod]
	public void RenameLevelScript_OnlyTheFirstMatchingTitleChanges()
		=> Assert.AreEqual("\"title\": \"B\",\r\n\"title\": \"A\",\r\n", Rename("\"title\": \"A\",\r\n\"title\": \"A\",\r\n", "A", "B"));

	[TestMethod]
	public void RenameLevelScript_NoMatchingLine_ReturnsNull()
		=> Assert.IsNull(new TrxScriptWriter().RenameLevelScript(s_uri, new StringTextSnapshot("\"title\": \"MyLevel\",\r\n"), "Missing", "NewLevel"));

	[TestMethod]
	public void RenameLevelScript_OtherPropertiesWithTheSameValue_AreLeftAlone()
		=> Assert.AreEqual("\"title\": \"New\",\r\n\"music\": \"Old\",\r\n", Rename("\"title\": \"Old\",\r\n\"music\": \"Old\",\r\n", "Old", "New"));
}
