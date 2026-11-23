using TombLib.Scripting.IrisScript.StringTables;

namespace TombLib.Scripting.Tests;

[TestClass]
[TestCategory("TextEditorBaseModernization")]
public sealed class IrisScriptStringTableSerializerTests
{
	[TestMethod]
	public void Parse_MixedLineEndingsAndEscapes_UsesExplicitParsedNewline()
	{
		IrisScriptStringTableParseResult result = IrisScriptStringTableParser.Parse(
			"\r\n; preamble\n[Strings] \r\nHello\\x3B world\\nnext\r[ExtraNG]\n42: Extra\\q\\nline\r\n",
			new IrisScriptStringTableParseOptions("\r\n"));

		Assert.IsTrue(result.IsSuccess);
		Assert.IsNotNull(result.Model);
		Assert.AreEqual(2, result.Model.Sections.Count);
		Assert.AreEqual("Strings", result.Model.Sections[0].Name);
		Assert.IsFalse(result.Model.Sections[0].IsExtraNg);
		Assert.AreEqual("Hello; world\r\nnext", result.Model.Sections[0].Rows[0].Value);
		Assert.AreEqual("Extra\\q\r\nline", result.Model.Sections[1].Rows[0].Value);
		Assert.AreEqual(42, result.Model.Sections[1].Rows[0].Id);
	}

	[TestMethod]
	public void Parse_CommentsAndBlankPreamble_AreNotPartOfModel()
	{
		IrisScriptStringTableParseResult result = IrisScriptStringTableParser.Parse(
			"; generated\r\n\n  ; another comment\r\n [Strings] \r\n ; ignored\r\n value ; inline comment\r\n");

		Assert.IsTrue(result.IsSuccess);
		Assert.AreEqual(1, result.Model!.Sections.Count);
		Assert.AreEqual(1, result.Model.Sections[0].Rows.Count);
		Assert.AreEqual(" value", result.Model.Sections[0].Rows[0].Value);
	}

	[TestMethod]
	public void Parse_UnexpectedPreambleText_ReturnsTypedDiagnostic()
	{
		IrisScriptStringTableParseResult result = IrisScriptStringTableParser.Parse(
			"unexpected text\n[Strings]\nvalue");

		Assert.IsFalse(result.IsSuccess);
		Assert.AreEqual(1, result.Diagnostics.Count);
		IrisScriptStringTableDiagnostic diagnostic = result.Diagnostics.Single();
		Assert.AreEqual(IrisScriptStringTableDiagnosticCode.UnexpectedPreambleText, diagnostic.Code);
		Assert.AreEqual(1, diagnostic.Line);
		Assert.AreEqual(1, diagnostic.Column);
		Assert.IsNull(result.Model);
	}

	[TestMethod]
	public void Parse_MalformedHeadersAndExtraNgRows_ReturnsExactDiagnostics()
	{
		IrisScriptStringTableParseResult result = IrisScriptStringTableParser.Parse(
			"[]\n[ExtraNG]\nnot a row\nabc: value\n[Closed\n[Strings]\nvalue");

		Assert.IsFalse(result.IsSuccess);
		Assert.AreEqual(4, result.Diagnostics.Count);
		AssertDiagnostic(result.Diagnostics[0], IrisScriptStringTableDiagnosticCode.MalformedSectionHeader, 1, 1);
		AssertDiagnostic(result.Diagnostics[1], IrisScriptStringTableDiagnosticCode.MalformedExtraNgRow, 3, 1);
		AssertDiagnostic(result.Diagnostics[2], IrisScriptStringTableDiagnosticCode.InvalidExtraNgId, 4, 1);
		AssertDiagnostic(result.Diagnostics[3], IrisScriptStringTableDiagnosticCode.MalformedSectionHeader, 5, 1);
		Assert.IsNull(result.Model);
	}

	[TestMethod]
	public void Parse_DuplicateSectionNames_ReturnsDiagnosticWithoutPublishableModel()
	{
		IrisScriptStringTableParseResult result = IrisScriptStringTableParser.Parse(
			"[Strings]\nfirst\n[strINGS]\nsecond");

		Assert.IsFalse(result.IsSuccess);
		Assert.AreEqual(1, result.Diagnostics.Count);
		IrisScriptStringTableDiagnostic diagnostic = result.Diagnostics.Single();
		Assert.AreEqual(IrisScriptStringTableDiagnosticCode.DuplicateSectionName, diagnostic.Code);
		Assert.AreEqual(3, diagnostic.Line);
		Assert.AreEqual(2, diagnostic.Column);
		Assert.IsNull(result.Model);
	}

	[TestMethod]
	public void Write_UsesExplicitNewlinesAndHeaderWithoutEnvironmentDependencies()
	{
		var table = new IrisScriptStringTable(
		[
			new IrisScriptStringTableSection(
				"Strings",
				false,
				[new IrisScriptStringTableRow(null, "one;two\r\nthree")]),
			new IrisScriptStringTableSection(
				"ExtraNG",
				true,
				[new IrisScriptStringTableRow(7, "seven")])
		]);

		string output = IrisScriptStringTableWriter.Write(
			table,
			new IrisScriptStringTableWriteOptions(
				IrisScriptStringTableNewlineStyle.Cr,
				new IrisScriptStringTableHeader("TombIDE", "9.9")));

		Assert.AreEqual(
			"; Automatically generated document using TombIDE 9.9\r" +
			"; Do not add any comments into this document as they are\r" +
			"; going to be removed next time the file is regenerated.\r" +
			"\r" +
			"[Strings]\r" +
			"one\\x3Btwo\\nthree\r" +
			"\r" +
			"[ExtraNG]\r" +
			"7: seven\r",
			output);
		Assert.IsFalse(output.Contains("\r\n", StringComparison.Ordinal));
	}

	[TestMethod]
	public void Write_NormalizedOutputCanBeParsedWithExplicitNewline()
	{
		var table = new IrisScriptStringTable(
		[
			new IrisScriptStringTableSection(
				"Strings",
				false,
				[new IrisScriptStringTableRow(null, "line one\nline two")])
		]);

		string output = IrisScriptStringTableWriter.Write(
			table,
			new IrisScriptStringTableWriteOptions(IrisScriptStringTableNewlineStyle.Lf));
		IrisScriptStringTableParseResult result = IrisScriptStringTableParser.Parse(
			output,
			new IrisScriptStringTableParseOptions("\n"));

		Assert.IsTrue(result.IsSuccess);
		Assert.AreEqual("line one\nline two", result.Model!.Sections[0].Rows[0].Value);
	}

	private static void AssertDiagnostic(
		IrisScriptStringTableDiagnostic diagnostic,
		IrisScriptStringTableDiagnosticCode code,
		int line,
		int column)
	{
		Assert.AreEqual(code, diagnostic.Code);
		Assert.AreEqual(line, diagnostic.Line);
		Assert.AreEqual(column, diagnostic.Column);
	}
}
