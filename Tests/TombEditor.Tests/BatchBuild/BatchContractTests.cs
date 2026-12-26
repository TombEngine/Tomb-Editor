using System.IO;
using TombEditor.BatchBuild;
using TombIDE.Core.Build;

namespace TombEditor.Tests.BatchBuild;

// The two ends of the batch build: the report that Tomb Editor writes and the parser of the IDE (TombIDE.Core). A change on one side that the other does not follow fails here.
[TestClass]
public class BatchContractTests
{
    [TestMethod]
    public void TheExitCodesOfTheEditorAreTheOnesTheIdeKnows()
    {
        Assert.AreEqual((int)BatchExitCode.Success, BatchExitCodes.Success);
        Assert.AreEqual((int)BatchExitCode.UnexpectedError, BatchExitCodes.UnexpectedError);
        Assert.AreEqual((int)BatchExitCode.InvalidArguments, BatchExitCodes.InvalidArguments);
        Assert.AreEqual((int)BatchExitCode.BuildFailed, BatchExitCodes.BuildFailed);
        Assert.AreEqual((int)BatchExitCode.Canceled, BatchExitCodes.Canceled);
        Assert.AreEqual((int)BatchExitCode.StartupFailed, BatchExitCodes.StartupFailed);
        Assert.AreEqual(Enum.GetValues<BatchExitCode>().Length, 6, "A new exit code needs its meaning in BuildService.");
    }

    [TestMethod]
    public void TheReportVersionAndPrefixAreTheOnesTheIdeReads()
    {
        Assert.AreEqual(BatchReport.FormatVersion, BuildOutputParser.FormatVersion);
        Assert.AreEqual(BatchReport.Prefix, BuildOutputParser.Prefix);
    }

    [TestMethod]
    public void EveryLineThatTheEditorWritesIsReadByTheIde()
    {
        var output = new StringWriter();
        var report = new BatchReport(output);

        report.Start(2);
        report.LevelStarted(1, 2, @"C:\Levels\A B\a.prj2");
        report.Progress(1, 41.6f, "Packing textures");
        report.Progress(1, -1.0f, "No percent");
        report.Info(1, "Loaded");
        report.Warn(1, "A warning");
        report.Result(1, BatchLevelResult.Succeeded(@"C:\Game\a.tr4"));
        report.Result(2, BatchLevelResult.Failed(BatchFailure.WadMissing, "The wad is gone."));
        report.Result(3, BatchLevelResult.Skipped(BatchFailure.NotPrj2, "Not a level."));
        report.Result(4, BatchLevelResult.Canceled());
        report.Error(BatchExitCode.StartupFailed, "Catalogs.");
        report.End(1, 1, 1, BatchExitCode.BuildFailed);

        BuildEvent[] events = [.. output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => BuildOutputParser.Parse(line))];

        CollectionAssert.AreEqual(
            new BuildEvent[]
            {
                new BuildStarted(2),
                new LevelBuildStarted(1, 2, @"C:\Levels\A B\a.prj2"),
                new BuildProgress(1, 42, "Packing textures"),
                new BuildProgress(1, null, "No percent"),
                new BuildNote(1, IsWarning: false, "Loaded"),
                new BuildNote(1, IsWarning: true, "A warning"),
                new LevelBuildFinished(1, LevelBuildStatus.Succeeded, null, @"C:\Game\a.tr4", string.Empty),
                new LevelBuildFinished(2, LevelBuildStatus.Failed, "WAD_MISSING", null, "The wad is gone."),
                new LevelBuildFinished(3, LevelBuildStatus.Skipped, "NOT_PRJ2", null, "Not a level."),
                new LevelBuildFinished(4, LevelBuildStatus.Canceled, "CANCELED", null, "The build was canceled."),
                new BuildErrorReported("STARTUP_FAILED", "Catalogs."),
                new BuildEnded(1, 1, 1, 3)
            },
            events);
    }
}
