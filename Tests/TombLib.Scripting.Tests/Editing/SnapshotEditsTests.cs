using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System.Text.RegularExpressions;
using TombLib.Scripting.Editing;

namespace TombLib.Scripting.Tests.Editing;

[TestClass]
public class SnapshotEditsTests
{
	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Project\Script\Script.txt");

	[TestMethod]
	[DataRow("", 0, 0, 0)]
	[DataRow("abc", 3, 0, 3)]
	[DataRow("ab\r\ncd", 4, 1, 0)]
	[DataRow("ab\r\ncd", 6, 1, 2)]
	[DataRow("ab\r\n", 4, 1, 0)]
	[DataRow("ab\ncd\n", 3, 1, 0)]
	public void GetPosition_ReturnsZeroBasedLineAndCharacter(string text, int offset, int line, int character)
		=> Assert.AreEqual(new TextPosition(line, character), SnapshotEdits.GetPosition(new StringTextSnapshot(text), offset));

	[TestMethod]
	public void Insert_AtTheEndOfAFileThatEndsWithABreak_InsertsOnTheLastEmptyLine()
	{
		const string text = "[Level]\r\nName=A\r\n";

		string result = WorkspaceEditText.Apply(text, SnapshotEdits.ToWorkspaceEdit(s_uri, SnapshotEdits.Insert(new StringTextSnapshot(text), text.Length, "X")));

		Assert.AreEqual(text + "X", result);
	}

	[TestMethod]
	public void ReplaceFirstMatchingLine_ReplacesOnlyTheFirstMatchAndKeepsTheTerminator()
	{
		const string text = "a\r\nb\r\nb\r\nc";

		TextEdit? edit = SnapshotEdits.ReplaceFirstMatchingLine(new StringTextSnapshot(text), line => line == "b" ? "B!" : null);

		Assert.AreEqual("a\r\nB!\r\nb\r\nc", WorkspaceEditText.Apply(text, SnapshotEdits.ToWorkspaceEdit(s_uri, edit)));
	}

	[TestMethod]
	public void ReplaceFirstMatchingLine_NoMatch_ReturnsNull()
		=> Assert.IsNull(SnapshotEdits.ReplaceFirstMatchingLine(new StringTextSnapshot("a\r\nb"), _ => null));

	[TestMethod]
	public void ReplaceFirstMatchingLine_IdenticalReplacement_ReturnsNull()
		=> Assert.IsNull(SnapshotEdits.ReplaceFirstMatchingLine(new StringTextSnapshot("a\r\nb"), line => line));

	[TestMethod]
	public void RenameFirstMatchingLine_RenamesTheOldNameInTheFirstCandidateThatHoldsIt()
	{
		const string text = "name: A\r\nname: B\r\nname: B\r\n";
		var nameLine = new Regex(@"^name:\s*");

		TextEdit? edit = SnapshotEdits.RenameFirstMatchingLine(new StringTextSnapshot(text), nameLine, line => nameLine.Replace(line, string.Empty).Trim(), "B", "C");

		Assert.AreEqual("name: A\r\nname: C\r\nname: B\r\n", WorkspaceEditText.Apply(text, SnapshotEdits.ToWorkspaceEdit(s_uri, edit)));
	}

	[TestMethod]
	public void RenameFirstMatchingLine_EmptyOldName_Throws()
	{
		var nameLine = new Regex(@"^name:");

		Assert.ThrowsException<ArgumentException>(() => SnapshotEdits.RenameFirstMatchingLine(new StringTextSnapshot("name: \r\n"), nameLine, line => string.Empty, string.Empty, "C"));
	}

	[TestMethod]
	public void RenameFirstMatchingLine_NullOldName_Throws()
	{
		var nameLine = new Regex(@"^name:");

		Assert.ThrowsException<ArgumentNullException>(() => SnapshotEdits.RenameFirstMatchingLine(new StringTextSnapshot("name: \r\n"), nameLine, line => string.Empty, null!, "C"));
	}

	[TestMethod]
	public void RenameFirstMatchingLine_LineThatDoesNotMatchThePattern_IsNotACandidate()
	{
		var nameLine = new Regex(@"^name:");

		Assert.IsNull(SnapshotEdits.RenameFirstMatchingLine(new StringTextSnapshot("title: B\r\n"), nameLine, line => "B", "B", "C"));
	}

	[TestMethod]
	public void ToWorkspaceEdit_NullEdit_ReturnsNull()
		=> Assert.IsNull(SnapshotEdits.ToWorkspaceEdit(s_uri, null));

	[TestMethod]
	public void ToWorkspaceEdit_Edit_HoldsOneDocumentWithTheEdit()
	{
		TextEdit edit = SnapshotEdits.Insert(new StringTextSnapshot("a"), 1, "b");

		WorkspaceEdit? workspaceEdit = SnapshotEdits.ToWorkspaceEdit(s_uri, edit);

		Assert.IsNotNull(workspaceEdit);
		Assert.AreEqual(1, workspaceEdit.DocumentEdits.Count);
		Assert.AreEqual(s_uri, workspaceEdit.DocumentEdits[0].DocumentUri);
		Assert.IsTrue(workspaceEdit.HasChanges);
	}
}
