using TombIDE.Core.Build;

namespace TombIDE.Core.Tests.Build;

/// <summary>
/// The reading of the report that Tomb Editor writes in batch mode (plan step 3.5). The lines are the ones that <c>BatchReport</c> writes; a test of the editor feeds the real writer to
/// this parser, so that the two cannot drift apart.
/// </summary>
[TestClass]
public class BuildOutputParserTests
{
	[TestMethod]
	public void EveryKindOfLineIsRead()
	{
		Assert.AreEqual(new BuildStarted(3), BuildOutputParser.Parse("TEB\tSTART\t1\t3"));
		Assert.AreEqual(new LevelBuildStarted(2, 3, @"C:\Levels\A B\a.prj2"), BuildOutputParser.Parse("TEB\tLEVEL\t2\t3\tC:\\Levels\\A B\\a.prj2"));
		Assert.AreEqual(new BuildProgress(1, 42, "Packing textures"), BuildOutputParser.Parse("TEB\tPROGRESS\t1\t42\tPacking textures"));
		Assert.AreEqual(new BuildNote(1, IsWarning: false, "Loaded"), BuildOutputParser.Parse("TEB\tINFO\t1\tLoaded"));
		Assert.AreEqual(new BuildNote(0, IsWarning: true, "Careful"), BuildOutputParser.Parse("TEB\tWARN\t0\tCareful"));
		Assert.AreEqual(new BuildErrorReported("INVALID_ARGUMENTS", "No list."), BuildOutputParser.Parse("TEB\tERROR\tINVALID_ARGUMENTS\tNo list."));
		Assert.AreEqual(new BuildEnded(1, 2, 3, 3), BuildOutputParser.Parse("TEB\tEND\t1\t2\t3\t3"));
	}

	[TestMethod]
	public void AResultHasItsStatusReasonAndOutput()
	{
		Assert.AreEqual(
			new LevelBuildFinished(1, LevelBuildStatus.Succeeded, null, @"C:\Game\a.tr4", string.Empty),
			BuildOutputParser.Parse("TEB\tRESULT\t1\tOK\t\tC:\\Game\\a.tr4\t"));
		Assert.AreEqual(
			new LevelBuildFinished(2, LevelBuildStatus.Failed, "NO_WAD", null, "No wad."),
			BuildOutputParser.Parse("TEB\tRESULT\t2\tFAILED\tNO_WAD\t\tNo wad."));
		Assert.AreEqual(new LevelBuildFinished(3, LevelBuildStatus.Skipped, "NOT_PRJ2", null, "x"), BuildOutputParser.Parse("TEB\tRESULT\t3\tSKIPPED\tNOT_PRJ2\t\tx"));
		Assert.AreEqual(new LevelBuildFinished(4, LevelBuildStatus.Canceled, "CANCELED", null, "x"), BuildOutputParser.Parse("TEB\tRESULT\t4\tCANCELED\tCANCELED\t\tx"));
	}

	[TestMethod]
	public void AProgressWithoutAPercentHasNone()
		=> Assert.AreEqual(new BuildProgress(3, null, "text"), BuildOutputParser.Parse("TEB\tPROGRESS\t3\t\ttext"));

	[TestMethod]
	public void AnyOtherLineIsKeptAsText_WithItsStream()
	{
		Assert.AreEqual(new BuildText("[02:51:23 INFO] Tomb Editor is starting", false), BuildOutputParser.Parse("[02:51:23 INFO] Tomb Editor is starting"));
		Assert.AreEqual(new BuildText("oops", true), BuildOutputParser.Parse("oops", isError: true));
		Assert.AreEqual(new BuildText(string.Empty, false), BuildOutputParser.Parse(string.Empty));
		Assert.AreEqual(new BuildText("TEBX\tSTART\t1\t1", false), BuildOutputParser.Parse("TEBX\tSTART\t1\t1"));
	}

	[TestMethod]
	public void ALaterKindOrAnUnreadableLineIsKeptAsText_AndNeverThrows()
	{
		string[] lines =
		[
			"TEB\tFUTURE\t1\tfield",
			"TEB",
			"TEB\t",
			"TEB\tSTART\tx\t1",
			"TEB\tSTART\t1",
			"TEB\tLEVEL\t1\t-2\tpath",
			"TEB\tPROGRESS\tone\t5\ttext",
			"TEB\tRESULT\t1\tMAYBE\t\t\ttext",
			"TEB\tRESULT\t1\tOK",
			"TEB\tEND\t1\t2\t3",
			"TEB\tEND\t1\t2\t3\t99999999999"
		];

		foreach (string line in lines)
			Assert.AreEqual(new BuildText(line, false), BuildOutputParser.Parse(line), line);
	}

	[TestMethod]
	public void AReportLineIsReadTheSameOnTheErrorStream()
		=> Assert.AreEqual(new BuildStarted(1), BuildOutputParser.Parse("TEB\tSTART\t1\t1", isError: true));

	[TestMethod]
	public void ALaterVersionMayAddFieldsToALine()
		=> Assert.AreEqual(new BuildEnded(1, 0, 0, 0), BuildOutputParser.Parse("TEB\tEND\t1\t0\t0\t0\textra"));
}
