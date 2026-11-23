using TombLib.Scripting.ClassicScript.StringTables;

namespace TombLib.Scripting.Tests;

[TestClass]
public sealed class ClassicScriptStringTableTextTests
{
	private const string Source = "; header comment\r\n[Strings]\r\nOne\r\nTwo ; keep me\r\n\r\n[PSXStrings]\r\nThree\r\n[ExtraNG]\r\n0: Zero\r\n1: One\r\n";

	[TestMethod]
	public void Parse_GivesRunningIdsAcrossTheNormalSections_AndTheWrittenIdsOfExtraNg()
	{
		var table = ClassicScriptStringTableText.Parse(Source);

		Assert.IsTrue(table.IsValid);
		Assert.AreEqual(3, table.Sections.Count);
		Assert.AreEqual(2, table.Sections[0].Rows.Count);
		Assert.AreEqual(2, table.Sections[1].Rows[0].Id, "The second section continues the numbering of the first.");
		Assert.AreEqual("$0002", table.Sections[1].Rows[0].Hex);
		Assert.AreEqual("$001", table.Sections[2].Rows[1].Hex);
		Assert.IsTrue(table.Sections[2].IsExtraNg);
		Assert.AreEqual("Two", table.Sections[0].Rows[1].Value);
	}

	[TestMethod]
	public void SetValue_ChangesOnlyTheSpanOfTheRow_AndKeepsCommentsAndLineEndings()
	{
		var table = ClassicScriptStringTableText.Parse(Source);

		string result = table.Apply(table.SetValue(0, 1, "New; value\nline 2"));

		Assert.AreEqual(Source.Replace("Two ; keep me", "New\\x3B value\\nline 2 ; keep me", StringComparison.Ordinal), result);
	}

	[TestMethod]
	public void SetValue_OfAnExtraNgRow_KeepsTheIdAndItsSpacing()
	{
		var table = ClassicScriptStringTableText.Parse(Source);

		string result = table.Apply(table.SetValue(2, 0, "Changed"));

		Assert.AreEqual(Source.Replace("0: Zero", "0: Changed", StringComparison.Ordinal), result);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("   ")]
	[DataRow("[Section]")]
	[DataRow(" [Notes]")]
	[DataRow("\t  [Notes]")]
	public void SetValue_WithNothingOrABracket_BecomesNull(string value)
	{
		var table = ClassicScriptStringTableText.Parse(Source);

		string result = table.Apply(table.SetValue(0, 0, value));

		Assert.IsTrue(result.Contains("[Strings]\r\nNULL\r\nTwo", StringComparison.Ordinal));
	}

	[TestMethod]
	[DataRow(" [Notes]")]
	[DataRow("   [Notes] more")]
	public void AValueThatLooksLikeASectionHeader_NeverMovesTheRowsAfterItIntoANewSection(string value)
	{
		var table = ClassicScriptStringTableText.Parse(Source);

		ClassicScriptStringTableText edited = ClassicScriptStringTableText.Parse(table.Apply(table.SetValue(0, 0, value)));

		Assert.IsTrue(edited.IsValid, "The text is still a string table.");
		Assert.AreEqual(table.Sections.Count, edited.Sections.Count, "No section was made.");
		CollectionAssert.AreEqual(table.Sections.Select(static section => section.Rows.Count).ToArray(), edited.Sections.Select(static section => section.Rows.Count).ToArray(), "Every row stays in its section.");
	}

	[TestMethod]
	public void AddRow_AppendsTheNextIdAfterTheLastRowOfTheSection()
	{
		var table = ClassicScriptStringTableText.Parse(Source);

		string result = table.Apply(table.AddRow(2));

		Assert.AreEqual(Source.TrimEnd() + "\r\n2: NULL\r\n", result);
	}

	[TestMethod]
	public void AddRow_ToAnEmptySectionAtTheEndOfAFileWithoutLineEnding_StartsAtZero()
	{
		var table = ClassicScriptStringTableText.Parse("[ExtraNG]");

		Assert.AreEqual("[ExtraNG]\r\n0: Text", table.Apply(table.AddRow(0, "Text")));
	}

	[TestMethod]
	public void AddRow_UsesTheLineEndingOfTheText()
	{
		var table = ClassicScriptStringTableText.Parse("[ExtraNG]\n4: A\n");

		Assert.AreEqual("[ExtraNG]\n4: A\n5: NULL\n", table.Apply(table.AddRow(0)));
	}

	[TestMethod]
	public void AddRow_ToANormalSection_Throws()
	{
		var table = ClassicScriptStringTableText.Parse(Source);

		Assert.ThrowsException<InvalidOperationException>(() => table.AddRow(0));
	}

	[TestMethod]
	public void RemoveLastRow_RemovesItsLineOnly()
	{
		var table = ClassicScriptStringTableText.Parse(Source);

		Assert.AreEqual(Source.Replace("1: One\r\n", string.Empty, StringComparison.Ordinal), table.Apply(table.RemoveLastRow(2)));
	}

	[TestMethod]
	public void RemoveLastRow_OfAFileWithoutLineEndingAtTheEnd_LeavesNoDanglingLine()
	{
		var table = ClassicScriptStringTableText.Parse("[ExtraNG]\r\n0: A\r\n1: B");

		Assert.AreEqual("[ExtraNG]\r\n0: A", table.Apply(table.RemoveLastRow(0)));
	}

	[TestMethod]
	public void ATextThatIsNoStringTable_HasNoSections_AndNoEdits()
	{
		var table = ClassicScriptStringTableText.Parse("junk\r\n[Strings]\r\nA\r\n");

		Assert.IsFalse(table.IsValid);
		Assert.AreEqual(0, table.Sections.Count);
		Assert.IsTrue(table.Diagnostics.Count > 0);
		Assert.ThrowsException<InvalidOperationException>(() => table.SetValue(0, 0, "x"));
	}

	[TestMethod]
	public void EveryRow_OfALargeTable_KeepsItsPlace()
	{
		string text = "[Strings]\r\n" + string.Join("\r\n", Enumerable.Range(0, 2000).Select(static i => "string " + i)) + "\r\n";
		var table = ClassicScriptStringTableText.Parse(text);

		string result = table.Apply(table.SetValue(0, 1500, "changed"));

		Assert.AreEqual(text.Replace("string 1500", "changed", StringComparison.Ordinal), result);
	}
}
