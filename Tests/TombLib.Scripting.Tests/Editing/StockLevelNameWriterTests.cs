using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.Editing;

namespace TombLib.Scripting.Tests.Editing;

[TestClass]
public class StockLevelNameWriterTests
{
	[TestMethod]
	[DataRow("EMPTY STRING SLOT 1")]
	[DataRow("  EMPTY STRING SLOT 12  ")]
	[DataRow("Level 5 = EMPTY STRING SLOT 7 ; reserved")]
	public void GetStringSlotReplacement_SlotLine_ReturnsLevelName(string lineText)
		=> Assert.AreEqual("My Level", StockLevelNameWriter.GetStringSlotReplacement(lineText, "My Level"));

	[TestMethod]
	[DataRow("")]
	[DataRow("EMPTY STRING SLOT")]
	[DataRow("EMPTY STRING SLOT x")]
	[DataRow("EMPTY  STRING SLOT 1")]
	[DataRow("My Level")]
	public void GetStringSlotReplacement_OtherLine_ReturnsNull(string lineText)
		=> Assert.IsNull(StockLevelNameWriter.GetStringSlotReplacement(lineText, "My Level"));

	[TestMethod]
	public void CreateStringSlotEdit_ReplacesTheWholeFirstSlotLine()
	{
		var snapshot = new StringTextSnapshot("[Strings]\r\nFirst\r\nEMPTY STRING SLOT 2\r\nEMPTY STRING SLOT 3\r\n");

		TextEdit? edit = StockLevelNameWriter.CreateStringSlotEdit(snapshot, "Caves");

		Assert.IsNotNull(edit);
		Assert.AreEqual("Caves", edit.NewText);
		Assert.AreEqual(new TextPosition(2, 0), edit.Range.Start);
		Assert.AreEqual(new TextPosition(2, "EMPTY STRING SLOT 2".Length), edit.Range.End);
	}

	[TestMethod]
	public void CreateStringSlotEdit_RangeCoversExactlyTheSlotLineText()
	{
		var snapshot = new StringTextSnapshot("A\nB\nEMPTY STRING SLOT 40\nC");

		TextEdit? edit = StockLevelNameWriter.CreateStringSlotEdit(snapshot, "Level");

		Assert.IsNotNull(edit);

		ITextLine line = snapshot.GetLineByNumber(edit.Range.Start.Line + 1);

		Assert.AreEqual("EMPTY STRING SLOT 40", snapshot.GetText(line.Offset, line.Length));
		Assert.AreEqual(line.Length, edit.Range.End.Character);
		Assert.AreEqual(edit.Range.Start.Line, edit.Range.End.Line);
	}

	[TestMethod]
	public void CreateStringSlotEdit_NoSlot_ReturnsNull()
	{
		var snapshot = new StringTextSnapshot("[Strings]\r\nFirst\r\nSecond\r\n");

		Assert.IsNull(StockLevelNameWriter.CreateStringSlotEdit(snapshot, "Caves"));
	}

	[TestMethod]
	public void CreateStringSlotEdit_EmptyDocument_ReturnsNull()
		=> Assert.IsNull(StockLevelNameWriter.CreateStringSlotEdit(new StringTextSnapshot(string.Empty), "Caves"));
}
