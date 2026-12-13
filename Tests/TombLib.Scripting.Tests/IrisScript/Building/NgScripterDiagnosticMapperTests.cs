using IrisScript;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using System.Text;
using System.Text.RegularExpressions;
using TombLib.Scripting.Building;
using TombLib.Scripting.IO;
using TombLib.Scripting.IrisScript.Building;
using CodeKitSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;
using NgSeverity = IrisScript.DiagnosticSeverity;

namespace TombLib.Scripting.Tests.IrisScript.Building;

[TestClass]
public class NgScripterDiagnosticMapperTests
{
	private const string Text = "[Level]\r\nName= Caves ; the first level\r\n  Fog= 1,2 \r\n; only a comment\r\n";

	// The compiler reads every byte of a file without a byte-order mark as one Windows-1252 character, and counts the columns of its diagnostics in
	// that text; the editor decodes the UTF-8, so the text of the file differs between them (a regression of F112: squiggles two characters too far right).
	private static readonly UTF8Encoding s_utf8 = new(false);

	private static CompilerDiagnostic Create(int? line, int column = 0, int length = 0, NgSeverity severity = NgSeverity.Error)
		=> new() { Code = DiagnosticIds.UnknownCommand, LineNumber = line, Column = column, Length = length, Severity = severity, Message = "message", SourceFile = @"C:\Script\script.txt" };

	private static string Slice(NgScripterText text, TextRange? range)
	{
		Assert.IsNotNull(range);

		return text.Editor.GetText(range.Value.Offset, range.Value.Length);
	}

	private static string EditorSlice(NgScripterText text, CompilerDiagnostic diagnostic)
		=> Slice(text, NgScripterDiagnosticMapper.GetRange(diagnostic, text));

	// Creates the diagnostic of the first occurrence of a token, as the compiler counts it in its own text (a line ends at CRLF, LF or CR).
	private static CompilerDiagnostic CreateAtToken(string compilerText, string token, NgSeverity severity = NgSeverity.Warning)
	{
		int offset = compilerText.IndexOf(token, StringComparison.Ordinal);
		MatchCollection breaks = Regex.Matches(compilerText[..offset], "\r\n|\r|\n");
		int lineStart = breaks.Count == 0 ? 0 : breaks[^1].Index + breaks[^1].Length;

		return Create(breaks.Count + 1, column: offset - lineStart, length: token.Length, severity);
	}

	[TestMethod]
	public void GetRange_ColumnAndLengthZero_MarksTheWholeLineWithoutItsCommentOrTrailingSpace()
		=> Assert.AreEqual("Name= Caves", EditorSlice(NgScripterText.Of(Text), Create(2)));

	[TestMethod]
	public void GetRange_ColumnAndLength_MarksThatSpan()
		=> Assert.AreEqual("Caves", EditorSlice(NgScripterText.Of(Text), Create(2, column: 6, length: 5)));

	[TestMethod]
	public void GetRange_LengthZeroAfterAColumn_MarksTheRestOfTheCodeWithoutTrailingSpace()
		=> Assert.AreEqual("Caves", EditorSlice(NgScripterText.Of(Text), Create(2, column: 6)));

	[TestMethod]
	public void GetRange_LengthBeyondTheLine_IsClampedToTheLine()
		=> Assert.AreEqual("Fog= 1,2 ", EditorSlice(NgScripterText.Of(Text), Create(3, column: 2, length: 500)));

	[TestMethod]
	public void GetRange_CommentOnlyLine_MarksTheWholeLine()
		=> Assert.AreEqual("; only a comment", EditorSlice(NgScripterText.Of(Text), Create(4)));

	[TestMethod]
	public void GetRange_LineBeyondTheFile_IsClampedToTheLastLine()
		=> Assert.IsNotNull(NgScripterDiagnosticMapper.GetRange(Create(99), NgScripterText.Of(Text)));

	[TestMethod]
	public void GetRange_NoLine_ReturnsNull()
		=> Assert.IsNull(NgScripterDiagnosticMapper.GetRange(Create(null), NgScripterText.Of(Text)));

	[TestMethod]
	public void ToProblemAndToDiagnostic_CarryTheCodeTheCompilerEmitted()
	{
		var diagnostic = Create(2);

		Assert.AreEqual(DiagnosticIds.UnknownCommand, NgScripterDiagnosticMapper.ToProblem(diagnostic, NgScripterText.Of(Text)).Code);
		Assert.AreEqual(DiagnosticIds.UnknownCommand, NgScripterDiagnosticMapper.ToDiagnostic(diagnostic, NgScripterText.Of(Text))?.Code);
	}

	[TestMethod]
	public void ToProblem_WithText_HasTheZeroBasedRangeOfTheMarkedText()
	{
		ScriptProblem problem = NgScripterDiagnosticMapper.ToProblem(Create(2, column: 6, length: 5), NgScripterText.Of(Text));

		Assert.AreEqual(new TextPositionRange(new TextPosition(1, 6), new TextPosition(1, 11)), problem.Range);
		Assert.AreEqual(@"C:\Script\script.txt", problem.FilePath);
		Assert.AreEqual("IrisScript", problem.Source);
		Assert.AreEqual(CodeKitSeverity.Error, problem.Severity);
	}

	[TestMethod]
	public void ToProblem_WithoutText_HasAnEmptyRangeAtTheLineAndColumn()
	{
		ScriptProblem problem = NgScripterDiagnosticMapper.ToProblem(Create(3, column: 4, length: 2), null);

		Assert.AreEqual(new TextPositionRange(new TextPosition(2, 4), new TextPosition(2, 4)), problem.Range);
	}

	[TestMethod]
	public void ToProblem_NoLine_HasNoRange()
		=> Assert.IsNull(NgScripterDiagnosticMapper.ToProblem(Create(null), NgScripterText.Of(Text)).Range);

	[TestMethod]
	[DataRow(NgSeverity.Error, CodeKitSeverity.Error)]
	[DataRow(NgSeverity.Warning, CodeKitSeverity.Warning)]
	[DataRow(NgSeverity.Hint, CodeKitSeverity.Hint)]
	public void ToSeverity_MapsEachCompilerSeverity(NgSeverity compiler, CodeKitSeverity expected)
		=> Assert.AreEqual(expected, NgScripterDiagnosticMapper.ToSeverity(compiler));

	[TestMethod]
	public void ToDiagnostic_TiedToALine_CarriesSourceAndRange()
	{
		Diagnostic? diagnostic = NgScripterDiagnosticMapper.ToDiagnostic(Create(2, column: 6, length: 5, NgSeverity.Warning), NgScripterText.Of(Text));

		Assert.IsNotNull(diagnostic);
		Assert.AreEqual("IrisScript", diagnostic.Source);
		Assert.AreEqual(CodeKitSeverity.Warning, diagnostic.Severity);
		Assert.AreEqual(new TextRange(new StringTextSnapshot(Text).GetLineByNumber(2).Offset + 6, 5), diagnostic.Range);
	}

	[TestMethod]
	public void ToDiagnostic_NoLine_ReturnsNull()
		=> Assert.IsNull(NgScripterDiagnosticMapper.ToDiagnostic(Create(null), NgScripterText.Of(Text)));

	[TestMethod]
	public void GetRange_Utf8WithoutMarkAfterANonAsciiLine_WholeLineStartsAtTheLine()
	{
		NgScripterText text = NgScripterText.FromBytes(s_utf8.GetBytes("[Level]\r\n; arrow \u2192 and caf\u00e9\r\nTriggerGroup= 22, 5, 406, 1, 2, 3 ; note\r\n"));

		Assert.AreEqual("TriggerGroup= 22, 5, 406, 1, 2, 3", EditorSlice(text, Create(3, severity: NgSeverity.Warning)));
	}

	[TestMethod]
	[DataRow("\tName= Caf\u00e9, Zo\u00eb, tail", "tail", DisplayName = "Token after non-ASCII text of its own line")]
	[DataRow("\tTriggerGroup= 1, 70000, 406, 1", "70000", DisplayName = "Tab-indented token after an equals sign")]
	[DataRow("  Fog= 1,\U0001F600,3", "3", DisplayName = "Token after a four-byte character")]
	public void GetRange_Utf8WithoutMark_TokenOfALineAfterNonAsciiText(string line, string token)
	{
		byte[] bytes = s_utf8.GetBytes("; arrow \u2192 \u2192\r\n" + line + "\r\n");
		NgScripterText text = NgScripterText.FromBytes(bytes);
		CompilerDiagnostic diagnostic = CreateAtToken(ScriptEncodings.Windows1252.GetString(bytes), token);

		Assert.AreEqual(token, EditorSlice(text, diagnostic));

		// The two readings differ in length, so the compiler's column alone would have marked other characters of the editor text.
		Assert.AreNotEqual(bytes.Length, text.EditorText.Length);
	}

	[TestMethod]
	[DataRow("\n", DisplayName = "LF only")]
	[DataRow("\r", DisplayName = "CR only")]
	[DataRow("\r\n", DisplayName = "CRLF")]
	public void GetRange_Utf8WithoutMark_AnyLineBreakMapsTheTokenOfTheNextLine(string lineBreak)
	{
		byte[] bytes = s_utf8.GetBytes("; \u2192" + lineBreak + "; caf\u00e9" + lineBreak + "Fog= 1, 70000, 3");
		NgScripterText text = NgScripterText.FromBytes(bytes);
		CompilerDiagnostic diagnostic = CreateAtToken(ScriptEncodings.Windows1252.GetString(bytes), "70000");

		Assert.AreEqual(3, diagnostic.LineNumber);
		Assert.AreEqual("70000", EditorSlice(text, diagnostic));
	}

	[TestMethod]
	public void GetRange_Utf8WithoutMark_RangeAtTheEndOfTheFileKeepsItsEnd()
	{
		// The last line has no line break, and its range ends exactly where the file does.
		byte[] bytes = s_utf8.GetBytes("; \u2192 \u2192\r\nFog= 1,2");
		NgScripterText text = NgScripterText.FromBytes(bytes);

		Assert.AreEqual("Fog= 1,2", EditorSlice(text, Create(2)));
		Assert.AreEqual("1,2", EditorSlice(text, Create(2, column: 5, length: 500)));
		Assert.IsNotNull(NgScripterDiagnosticMapper.GetRange(Create(99), text));
	}

	[TestMethod]
	public void GetRange_EditorTextOfAnotherLength_IsClampedToTheEditorText()
	{
		// An editor that holds a text of another length than the file (a multi-byte code page) cannot be mapped; the range stays inside it.
		byte[] bytes = s_utf8.GetBytes("; \u2192\r\nFog= 1,2 ; a long comment of the compiler text\r\n");
		NgScripterText text = NgScripterText.FromBytes(bytes, openText: "; x\r\nFog= 1,2");

		TextRange? range = NgScripterDiagnosticMapper.GetRange(Create(2, column: 5, length: 500), text);

		Assert.IsNotNull(range);
		Assert.IsTrue(range.Value.Offset >= 0 && range.Value.EndOffset <= text.EditorText.Length);
	}

	[TestMethod]
	public void ToProblem_Utf8WithoutMark_HasThePositionOfTheTokenInTheEditorText()
	{
		byte[] bytes = s_utf8.GetBytes("; \u2192\r\n\tTriggerGroup= 1, 70000, 406, 1\r\n");
		NgScripterText text = NgScripterText.FromBytes(bytes);
		CompilerDiagnostic diagnostic = CreateAtToken(ScriptEncodings.Windows1252.GetString(bytes), "70000", NgSeverity.Error);

		ScriptProblem problem = NgScripterDiagnosticMapper.ToProblem(diagnostic, text);

		Assert.AreEqual(new TextPositionRange(new TextPosition(1, 18), new TextPosition(1, 23)), problem.Range);
	}

	[TestMethod]
	public void FromBytes_WindowsOneThousandTwoHundredFiftyTwoOrByteOrderMark_IsOneReading()
	{
		byte[] ansi = ScriptEncodings.Windows1252.GetBytes("; caf\u00e9\r\nFog= 1,2\r\n");
		byte[] marked = [0xEF, 0xBB, 0xBF, .. s_utf8.GetBytes("; \u2192\r\nFog= 1,2\r\n")];
		byte[] utf16 = [0xFF, 0xFE, .. Encoding.Unicode.GetBytes("; \u2192\r\nFog= 1,2\r\n")];

		foreach (byte[] bytes in new[] { ansi, marked, utf16 })
		{
			NgScripterText text = NgScripterText.FromBytes(bytes);

			Assert.AreSame(text.Compiler, text.Editor);
			Assert.AreEqual("Fog= 1,2", EditorSlice(text, Create(2, severity: NgSeverity.Warning)));
		}
	}

	[TestMethod]
	public void FromBytes_BytesThatNoStrictDecoderAccepts_NeverThrowAndReadAsTheCompilerDoes()
	{
		// A byte that Windows-1252 leaves undefined (a Polish or Czech file the editor opens as Windows-1250), invalid UTF-8 after a UTF-8 mark,
		// and a UTF-32 mark: the compiler reads each of them, so building the text does too.
		byte[] undefined = [.. "; Z"u8, 0x9D, .. "\r\nFog= 1,2\r\n"u8];
		byte[] badAfterMark = [0xEF, 0xBB, 0xBF, .. "; "u8, 0xFF, 0xC3, .. "\r\nFog= 1,2\r\n"u8];
		byte[] utf32 = [0xFF, 0xFE, 0x00, 0x00, .. Encoding.UTF32.GetBytes("; x\r\nFog= 1,2\r\n")];

		foreach (byte[] bytes in new[] { undefined, badAfterMark, utf32 })
		{
			NgScripterText text = NgScripterText.FromBytes(bytes);

			Assert.AreEqual("Fog= 1,2", EditorSlice(text, Create(2, severity: NgSeverity.Warning)));
		}
	}

	[TestMethod]
	public void FromBytes_FileThatTheEditorReopenedAsWindows1252_KeepsItsOffsets()
	{
		byte[] bytes = s_utf8.GetBytes("; \u2192\r\nTriggerGroup= 1, 70000, 406, 1\r\n");
		string compilerText = ScriptEncodings.Windows1252.GetString(bytes);

		// The editor text of a file that was reopened as Windows-1252 is the compiler's text, so no offset moves.
		NgScripterText reopened = NgScripterText.FromBytes(bytes, openText: compilerText);

		Assert.AreEqual("70000", EditorSlice(reopened, CreateAtToken(compilerText, "70000")));

		// The editor text of a file that was opened as UTF-8 is mapped from the compiler's text.
		NgScripterText utf8 = NgScripterText.FromBytes(bytes, openText: s_utf8.GetString(bytes));

		Assert.AreEqual("70000", EditorSlice(utf8, CreateAtToken(compilerText, "70000")));
	}
}
