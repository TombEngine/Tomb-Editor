using TombLib.Scripting.IrisScript.Cleaning;

namespace TombLib.Scripting.Tests;

[TestClass]
public class IrisScriptDocumentFormatterTests
{
	[TestMethod]
	public void FormatDocument_UsesConfiguredSpacingRulesAndTrimsTrailingWhitespace()
	{
		var formatter = new IrisScriptDocumentFormatter
		{
			SpaceBeforeEquals = true,
			SpaceAfterEquals = true,
			SpaceBeforeComma = false,
			SpaceAfterComma = true,
			CollapseMultipleSpaces = false
		};

		string formatted = formatter.FormatDocument("Customize= CUST_BAR,foo   \r\nLegend =1\t");

		Assert.AreEqual("Customize = CUST_BAR, foo\r\nLegend = 1", formatted);
	}

	[TestMethod]
	public void FormatDocument_IsIdempotentAcrossRepresentativeScriptLines()
	{
		var formatter = new IrisScriptDocumentFormatter
		{
			SpaceBeforeEquals = true,
			SpaceAfterEquals = true,
			SpaceBeforeComma = false,
			SpaceAfterComma = true,
			CollapseMultipleSpaces = true
		};
		string[] inputs =
		[
			"Legend=1\r\nCustomize =  CUST_BAR,foo   ",
			"\tLegend = 1\t\nCustomize= CUST_BAR, foo",
			"Malformed command =\r\n#INCLUDE = file,",
			"Name=\"Level=1, test\"  \r\n; inline comment = unchanged",
			"#DEFINE FOO = 1\nLegend = 1 ; continuation"
		];

		foreach (string input in inputs)
		{
			string formatted = formatter.FormatDocument(input);

			Assert.AreEqual(formatted, formatter.FormatDocument(formatted), input);
		}
	}

	// F98: everything from the ; to the end of the line is a comment and stays as written; the rules apply to the code before it.
	private static IrisScriptDocumentFormatter CreateRuleFormatter()
		=> new() { SpaceBeforeEquals = true, SpaceAfterEquals = true, SpaceBeforeComma = true, SpaceAfterComma = true, CollapseMultipleSpaces = true };

	[TestMethod]
	public void ATrailingComment_IsKeptAsWritten_AndSoIsTheGapBeforeIt()
	{
		IrisScriptDocumentFormatter formatter = CreateRuleFormatter();
		const string line = "Legend=1,2   ; keep  a=b,c  d  ";
		const string expected = "Legend = 1 , 2   ; keep  a=b,c  d  ";

		Assert.AreEqual(expected, formatter.FormatSingleLine(line), "The comment keeps its spaces, its commas and its trailing whitespace; the gap before it stays.");
		Assert.AreEqual(expected, formatter.FormatDocument(line));
	}

	[TestMethod]
	public void AWholeLineComment_IsKeptAsWritten_WithItsIndentation()
	{
		IrisScriptDocumentFormatter formatter = CreateRuleFormatter();

		foreach (string line in new[] { "; a=b,c  d", "  ;a=b,c  d  ", "\t;  Legend=1,2", ";" })
		{
			Assert.AreEqual(line, formatter.FormatSingleLine(line), line);
			Assert.AreEqual(line, formatter.FormatDocument(line), line);
		}
	}

	[TestMethod]
	public void ASemicolonInsideQuotes_StartsAComment_BecauseIrisScriptHasNoStringLiterals()
	{
		// The rule of the language service, the diagnostics and the NG compiler: a ; starts a comment wherever it stands.
		IrisScriptDocumentFormatter formatter = CreateRuleFormatter();

		Assert.AreEqual("Legend = \"a;b=c,d  e\"", formatter.FormatSingleLine("Legend=\"a;b=c,d  e\""));
		Assert.AreEqual("Name = \"x\" , y ;  \"z\"  =1", formatter.FormatSingleLine("Name=\"x\",  y ;  \"z\"  =1"), "Only the code before the first ; is formatted.");
	}

	[TestMethod]
	public void ACommentedOutBlock_IsKeptExactlyAsWritten_AndTheCodeAroundItIsFormatted()
	{
		IrisScriptDocumentFormatter formatter = CreateRuleFormatter();
		string input = string.Join("\r\n", "Name=A,B", ";[Level]", ";Name=  x,y   z", ";   Legend =1,2  ", "  ;Level= DATA\\KARNAK,105", "Legend=2");
		string expected = string.Join("\r\n", "Name = A , B", ";[Level]", ";Name=  x,y   z", ";   Legend =1,2  ", "  ;Level= DATA\\KARNAK,105", "Legend = 2");

		Assert.AreEqual(expected, formatter.FormatDocument(input));
	}

	[TestMethod]
	public void EveryLineOfARangeThatIncludesAComment_IsFormattedByTheSameRule_ForAFormatSelection()
	{
		// IrisScript registers no range formatter yet; a Format Selection formats the lines of the range with FormatSingleLine, as the document formatter does.
		IrisScriptDocumentFormatter formatter = CreateRuleFormatter();
		string[] range = ["Legend=1,2 ;a=b,c  d", ";x=1,2", "Name=1,2"];

		CollectionAssert.AreEqual(new[] { "Legend = 1 , 2 ;a=b,c  d", ";x=1,2", "Name = 1 , 2" }, range.Select(formatter.FormatSingleLine).ToArray());
	}

	[TestMethod]
	public void ALoneCarriageReturn_IsALineBreak_AndTheLineAfterItIsNotJoinedIntoAComment()
	{
		IrisScriptDocumentFormatter formatter = CreateRuleFormatter();

		// Dropping the CR would join "c" onto the comment of the first line and leave "c" as part of it.
		Assert.AreEqual("a = 1\r; keep\rc = 2", formatter.FormatDocument("a=1\r; keep\rc=2"));
		Assert.AreEqual("a = 1 ; keep\rc = 2", formatter.FormatDocument("a=1 ; keep\rc=2"));
	}

	[TestMethod]
	public void FormatDocument_KeepsEachLineBreakAsTheDocumentHasIt()
	{
		IrisScriptDocumentFormatter formatter = CreateRuleFormatter();

		Assert.AreEqual("a = 1\r\nb = 2\nc = 3\rd = 4\r\n", formatter.FormatDocument("a=1\r\nb=2\nc=3\rd=4\r\n"));
		Assert.AreEqual("a = 1\n\n\nb = 2", formatter.FormatDocument("a=1  \n\n\nb=2"));
		Assert.AreEqual("\r\r", formatter.FormatDocument("\r\r"));
	}

	[TestMethod]
	public void FormatCompilerOutput_RemovesSpacesBeforeEqualsWithoutChangingSpacesAfterEquals()
	{
		string formatted = IrisScriptDocumentFormatter.FormatCompilerOutput("Legend =1   \r\nCustomize =  CUST_BAR\t");

		Assert.AreEqual("Legend=1\r\nCustomize=  CUST_BAR", formatted);
	}

	[TestMethod]
	public void FormatCompilerOutput_TreatsALoneCarriageReturnAsALineBreak_AndWritesEveryBreakAsCrLf()
	{
		// Dropping the CR would join "c=2" onto the comment of the line before it, and the compiler would never see it.
		Assert.AreEqual("a=1\r\n; keep\r\nc=2", IrisScriptDocumentFormatter.FormatCompilerOutput("a =1\r; keep\rc =2"));
		Assert.AreEqual("a=1\r\nb=2\r\nc=3\r\n", IrisScriptDocumentFormatter.FormatCompilerOutput("a =1  \r\nb =2\nc =3\r\n"));
	}
}
