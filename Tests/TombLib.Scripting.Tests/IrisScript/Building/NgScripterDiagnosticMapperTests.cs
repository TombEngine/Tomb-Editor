using IrisScript;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.Building;
using TombLib.Scripting.IrisScript.Building;
using NgSeverity = IrisScript.DiagnosticSeverity;

namespace TombLib.Scripting.Tests.IrisScript.Building;

[TestClass]
public class NgScripterDiagnosticMapperTests
{
	private const string Text = "[Level]\r\nName= Caves ; the first level\r\n  Fog= 1,2 \r\n; only a comment\r\n";

	private static CompilerDiagnostic Create(int? line, int column = 0, int length = 0, NgSeverity severity = NgSeverity.Error)
		=> new() { Code = DiagnosticIds.UnknownCommand, LineNumber = line, Column = column, Length = length, Severity = severity, Message = "message", SourceFile = @"C:\Script\script.txt" };

	private static string Slice(TextRange? range)
		=> new StringTextSnapshot(Text).GetText(range!.Value.Offset, range.Value.Length);

	[TestMethod]
	public void GetRange_ColumnAndLengthZero_MarksTheWholeLineWithoutItsCommentOrTrailingSpace()
		=> Assert.AreEqual("Name= Caves", Slice(NgScripterDiagnosticMapper.GetRange(Create(2), new StringTextSnapshot(Text))));

	[TestMethod]
	public void GetRange_ColumnAndLength_MarksThatSpan()
		=> Assert.AreEqual("Caves", Slice(NgScripterDiagnosticMapper.GetRange(Create(2, column: 6, length: 5), new StringTextSnapshot(Text))));

	[TestMethod]
	public void GetRange_LengthZeroAfterAColumn_MarksTheRestOfTheCodeWithoutTrailingSpace()
		=> Assert.AreEqual("Caves", Slice(NgScripterDiagnosticMapper.GetRange(Create(2, column: 6), new StringTextSnapshot(Text))));

	[TestMethod]
	public void GetRange_LengthBeyondTheLine_IsClampedToTheLine()
		=> Assert.AreEqual("Fog= 1,2 ", Slice(NgScripterDiagnosticMapper.GetRange(Create(3, column: 2, length: 500), new StringTextSnapshot(Text))));

	[TestMethod]
	public void GetRange_CommentOnlyLine_MarksTheWholeLine()
		=> Assert.AreEqual("; only a comment", Slice(NgScripterDiagnosticMapper.GetRange(Create(4), new StringTextSnapshot(Text))));

	[TestMethod]
	public void GetRange_LineBeyondTheFile_IsClampedToTheLastLine()
	{
		TextRange? range = NgScripterDiagnosticMapper.GetRange(Create(99), new StringTextSnapshot(Text));

		Assert.IsNotNull(range);
	}

	[TestMethod]
	public void GetRange_NoLine_ReturnsNull()
		=> Assert.IsNull(NgScripterDiagnosticMapper.GetRange(Create(null), new StringTextSnapshot(Text)));

	[TestMethod]
	public void ToProblemAndToDiagnostic_CarryTheCodeTheCompilerEmitted()
	{
		var diagnostic = Create(2);

		Assert.AreEqual(DiagnosticIds.UnknownCommand, NgScripterDiagnosticMapper.ToProblem(diagnostic, new StringTextSnapshot(Text)).Code);
		Assert.AreEqual(DiagnosticIds.UnknownCommand, NgScripterDiagnosticMapper.ToDiagnostic(diagnostic, new StringTextSnapshot(Text))?.Code);
	}

	[TestMethod]
	public void ToProblem_WithText_HasTheZeroBasedRangeOfTheMarkedText()
	{
		ScriptProblem problem = NgScripterDiagnosticMapper.ToProblem(Create(2, column: 6, length: 5), new StringTextSnapshot(Text));

		Assert.AreEqual(new TextPositionRange(new TextPosition(1, 6), new TextPosition(1, 11)), problem.Range);
		Assert.AreEqual(@"C:\Script\script.txt", problem.FilePath);
		Assert.AreEqual("IrisScript", problem.Source);
		Assert.AreEqual(Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Error, problem.Severity);
	}

	[TestMethod]
	public void ToProblem_WithoutText_HasAnEmptyRangeAtTheLineAndColumn()
	{
		ScriptProblem problem = NgScripterDiagnosticMapper.ToProblem(Create(3, column: 4, length: 2), (ITextSnapshot?)null);

		Assert.AreEqual(new TextPositionRange(new TextPosition(2, 4), new TextPosition(2, 4)), problem.Range);
	}

	[TestMethod]
	public void ToProblem_NoLine_HasNoRange()
		=> Assert.IsNull(NgScripterDiagnosticMapper.ToProblem(Create(null), new StringTextSnapshot(Text)).Range);

	[TestMethod]
	[DataRow(NgSeverity.Error, Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Error)]
	[DataRow(NgSeverity.Warning, Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Warning)]
	[DataRow(NgSeverity.Hint, Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Hint)]
	public void ToSeverity_MapsEachCompilerSeverity(NgSeverity compiler, Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity expected)
		=> Assert.AreEqual(expected, NgScripterDiagnosticMapper.ToSeverity(compiler));

	[TestMethod]
	public void ToDiagnostic_TiedToALine_CarriesSourceAndRange()
	{
		Diagnostic? diagnostic = NgScripterDiagnosticMapper.ToDiagnostic(Create(2, column: 6, length: 5, NgSeverity.Warning), new StringTextSnapshot(Text));

		Assert.IsNotNull(diagnostic);
		Assert.AreEqual("IrisScript", diagnostic.Source);
		Assert.AreEqual(Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Warning, diagnostic.Severity);
		Assert.AreEqual(new TextRange(new StringTextSnapshot(Text).GetLineByNumber(2).Offset + 6, 5), diagnostic.Range);
	}

	[TestMethod]
	public void ToDiagnostic_NoLine_ReturnsNull()
		=> Assert.IsNull(NgScripterDiagnosticMapper.ToDiagnostic(Create(null), new StringTextSnapshot(Text)));

	// The compiler reads every byte of a file without a byte-order mark as one Windows-1252 character, and counts the columns of its diagnostics in
	// that text; the editor decodes the UTF-8, so the text of the file differs between them (a regression of F112: squiggles two characters too far right).
	private static readonly System.Text.Encoding s_utf8 = new System.Text.UTF8Encoding(false);

	private static string ReadAsCompiler(byte[] bytes)
		=> TombLib.Scripting.IO.ScriptEncodings.Windows1252.GetString(bytes);

	// Creates the diagnostic of the first occurrence of a token, as the compiler counts it in its own text.
	private static CompilerDiagnostic CreateAtToken(string compilerText, string token, NgSeverity severity = NgSeverity.Warning)
	{
		int offset = compilerText.IndexOf(token, StringComparison.Ordinal);
		int lineStart = compilerText.LastIndexOf('\n', offset) + 1;
		int line = compilerText.AsSpan(0, offset).Count('\n') + 1;

		return Create(line, column: offset - lineStart, length: token.Length, severity);
	}

	private static string EditorSlice(NgScripterText text, CompilerDiagnostic diagnostic)
	{
		TextRange range = NgScripterDiagnosticMapper.GetRange(diagnostic, text)!.Value;

		return text.Editor.GetText(range.Offset, range.Length);
	}

	[TestMethod]
	public void GetRange_Utf8WithoutMarkAfterANonAsciiLine_WholeLineStartsAtTheLine()
	{
		byte[] bytes = s_utf8.GetBytes("[Level]\r\n; arrow \u2192 and caf\u00e9\r\nTriggerGroup= 22, 5, 406, 1, 2, 3 ; note\r\n");
		NgScripterText text = NgScripterText.FromBytes(bytes);

		Assert.AreEqual("TriggerGroup= 22, 5, 406, 1, 2, 3", EditorSlice(text, Create(3, severity: NgSeverity.Warning)));
	}

	[TestMethod]
	[DataRow("\tName= Caf\u00e9, Zo\u00eb, tail", "tail", DisplayName = "Token after non-ASCII text of its own line")]
	[DataRow("\tTriggerGroup= 1, 70000, 406, 1", "70000", DisplayName = "Tab-indented token after an equals sign")]
	[DataRow("  Fog= 1,\U0001F600,3", "3", DisplayName = "Token after a four-byte character")]
	public void GetRange_Utf8WithoutMark_TokenOfALineAfterNonAsciiText(string line, string token)
	{
		byte[] bytes = s_utf8.GetBytes("; arrow \u2192 \u2192\r\n" + line + "\r\n");
		string compilerText = ReadAsCompiler(bytes);
		NgScripterText text = NgScripterText.FromBytes(bytes);
		CompilerDiagnostic diagnostic = CreateAtToken(compilerText, token);

		Assert.AreEqual(token, EditorSlice(text, diagnostic));

		// The compiler's own reading marks other characters, which is what the drawn squiggle looked like.
		TextRange raw = NgScripterDiagnosticMapper.GetRange(diagnostic, text.Compiler)!.Value;

		Assert.AreEqual(token, text.Compiler.GetText(raw.Offset, raw.Length));
	}

	[TestMethod]
	public void ToProblem_Utf8WithoutMark_HasThePositionOfTheTokenInTheEditorText()
	{
		byte[] bytes = s_utf8.GetBytes("; \u2192\r\n\tTriggerGroup= 1, 70000, 406, 1\r\n");
		NgScripterText text = NgScripterText.FromBytes(bytes);
		CompilerDiagnostic diagnostic = CreateAtToken(ReadAsCompiler(bytes), "70000", NgSeverity.Error);

		ScriptProblem problem = NgScripterDiagnosticMapper.ToProblem(diagnostic, text);

		Assert.AreEqual(new TextPositionRange(new TextPosition(1, 18), new TextPosition(1, 23)), problem.Range);
	}

	[TestMethod]
	public void FromBytes_WindowsOneThousandTwoHundredFiftyTwoOrByteOrderMark_IsOneReading()
	{
		byte[] ansi = TombLib.Scripting.IO.ScriptEncodings.Windows1252.GetBytes("; caf\u00e9\r\nFog= 1,2\r\n");
		byte[] marked = [0xEF, 0xBB, 0xBF, .. s_utf8.GetBytes("; \u2192\r\nFog= 1,2\r\n")];

		foreach (byte[] bytes in new[] { ansi, marked })
		{
			NgScripterText text = NgScripterText.FromBytes(bytes);

			Assert.AreSame(text.Compiler, text.Editor);
			Assert.AreEqual("Fog= 1,2", EditorSlice(text, Create(2, severity: NgSeverity.Warning)));
		}
	}
}
