using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.Building;
using TombLib.Scripting.ClassicScript.Building;
using TRNGScriptCompiler;
using NgSeverity = TRNGScriptCompiler.DiagnosticSeverity;

namespace TombLib.Scripting.Tests.ClassicScript.Building;

[TestClass]
public class NgScripterDiagnosticMapperTests
{
	private const string Text = "[Level]\r\nName= Caves ; the first level\r\n  Fog= 1,2 \r\n; only a comment\r\n";

	private static CompilerDiagnostic Create(int? line, int column = 0, int length = 0, NgSeverity severity = NgSeverity.Error)
		=> new() { LineNumber = line, Column = column, Length = length, Severity = severity, Message = "message", SourceFile = @"C:\Script\script.txt" };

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
	public void ToProblemAndToDiagnostic_CarryTheStableCodeOfTheDiagnostic()
	{
		var diagnostic = Create(2);

		Assert.AreEqual(TRNGScriptCompiler.LanguageService.ClassicScriptDiagnosticCodes.Unclassified, NgScripterDiagnosticMapper.ToProblem(diagnostic, new StringTextSnapshot(Text)).Code);
		Assert.AreEqual(TRNGScriptCompiler.LanguageService.ClassicScriptDiagnosticCodes.Unclassified, NgScripterDiagnosticMapper.ToDiagnostic(diagnostic, new StringTextSnapshot(Text))?.Code);
	}

	[TestMethod]
	public void ToProblem_WithText_HasTheZeroBasedRangeOfTheMarkedText()
	{
		ScriptProblem problem = NgScripterDiagnosticMapper.ToProblem(Create(2, column: 6, length: 5), new StringTextSnapshot(Text));

		Assert.AreEqual(new TextPositionRange(new TextPosition(1, 6), new TextPosition(1, 11)), problem.Range);
		Assert.AreEqual(@"C:\Script\script.txt", problem.FilePath);
		Assert.AreEqual("NG_Scripter.NET", problem.Source);
		Assert.AreEqual(Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Error, problem.Severity);
	}

	[TestMethod]
	public void ToProblem_WithoutText_HasAnEmptyRangeAtTheLineAndColumn()
	{
		ScriptProblem problem = NgScripterDiagnosticMapper.ToProblem(Create(3, column: 4, length: 2), null);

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
		Assert.AreEqual("NG_Scripter.NET", diagnostic.Source);
		Assert.AreEqual(Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Warning, diagnostic.Severity);
		Assert.AreEqual(new TextRange(new StringTextSnapshot(Text).GetLineByNumber(2).Offset + 6, 5), diagnostic.Range);
	}

	[TestMethod]
	public void ToDiagnostic_NoLine_ReturnsNull()
		=> Assert.IsNull(NgScripterDiagnosticMapper.ToDiagnostic(Create(null), new StringTextSnapshot(Text)));
}
