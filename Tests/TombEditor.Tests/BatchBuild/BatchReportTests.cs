using System.IO;
using TombEditor.BatchBuild;

namespace TombEditor.Tests.BatchBuild;

[TestClass]
public class BatchReportTests
{
    [TestMethod]
    public void EveryLineStartsWithThePrefixAndATab_AndFieldsAreSeparatedByTabs()
    {
        var (report, output) = Create();

        report.Start(2);
        report.LevelStarted(1, 2, @"C:\Levels\A B\a.prj2");
        report.Progress(1, 41.6f, "Packing textures");
        report.Info(1, "Loaded");
        report.Warn(1, "A warning");
        report.Result(1, BatchLevelResult.Succeeded(@"C:\Game\a.tr4"));
        report.Result(2, BatchLevelResult.Failed(BatchFailure.NoWad, "No wad."));
        report.End(1, 1, 0, BatchExitCode.BuildFailed);

        string[] lines = Lines(output);

        CollectionAssert.AreEqual(
            new[]
            {
                "TEB\tSTART\t1\t2",
                "TEB\tLEVEL\t1\t2\tC:\\Levels\\A B\\a.prj2",
                "TEB\tPROGRESS\t1\t42\tPacking textures",
                "TEB\tINFO\t1\tLoaded",
                "TEB\tWARN\t1\tA warning",
                "TEB\tRESULT\t1\tOK\t\tC:\\Game\\a.tr4\t",
                "TEB\tRESULT\t2\tFAILED\tNO_WAD\t\tNo wad.",
                "TEB\tEND\t1\t1\t0\t3"
            },
            lines);
    }

    [TestMethod]
    public void TabsAndLineBreaksInTextBecomeSpaces_SoALineIsAlwaysOneLine()
    {
        var (report, output) = Create();

        report.Warn(0, "first\r\nsecond\tthird\n");

        CollectionAssert.AreEqual(new[] { "TEB\tWARN\t0\tfirst  second third" }, Lines(output));
    }

    [TestMethod]
    public void AProgressWithoutAPercentHasAnEmptyField_AndThePercentIsClamped()
    {
        var (report, output) = Create();

        report.Progress(3, -1.0f, "text");
        report.Progress(3, 250.0f, "text");

        CollectionAssert.AreEqual(new[] { "TEB\tPROGRESS\t3\t\ttext", "TEB\tPROGRESS\t3\t100\ttext" }, Lines(output));
    }

    [TestMethod]
    public void AnErrorNamesTheExitCodeInCapitalLettersWithUnderscores()
    {
        var (report, output) = Create();

        report.Error(BatchExitCode.InvalidArguments, "No list.");
        report.Error(BatchExitCode.UnexpectedError, "Boom.");
        report.Error(BatchExitCode.StartupFailed, "Catalogs.");

        CollectionAssert.AreEqual(
            new[] { "TEB\tERROR\tINVALID_ARGUMENTS\tNo list.", "TEB\tERROR\tUNEXPECTED_ERROR\tBoom.", "TEB\tERROR\tSTARTUP_FAILED\tCatalogs." },
            Lines(output));
    }

    [TestMethod]
    public void EveryFailureReasonIsWrittenAsOneUpperSnakeWord()
    {
        var (report, output) = Create();

        foreach (BatchFailure failure in Enum.GetValues<BatchFailure>().Where(failure => failure != BatchFailure.None))
            report.Result(1, BatchLevelResult.Failed(failure, "x"));

        string[] reasons = Lines(output).Select(line => line.Split('\t')[4]).ToArray();

        CollectionAssert.AreEqual(
            new[] { "NOT_PRJ2", "FILE_MISSING", "OPEN_FAILED", "UNSUPPORTED_PROJECT", "NO_WAD", "WAD_MISSING", "TEXTURE_MISSING", "INVALID_OUTPUT", "COMPILE_FAILED", "UNEXPECTED", "CANCELED" },
            reasons);
    }

    [TestMethod]
    public void ExitCodesAreTheDocumentedNumbers()
    {
        Assert.AreEqual(0, (int)BatchExitCode.Success);
        Assert.AreEqual(1, (int)BatchExitCode.UnexpectedError);
        Assert.AreEqual(2, (int)BatchExitCode.InvalidArguments);
        Assert.AreEqual(3, (int)BatchExitCode.BuildFailed);
        Assert.AreEqual(4, (int)BatchExitCode.Canceled);
        Assert.AreEqual(5, (int)BatchExitCode.StartupFailed);
    }

    [TestMethod]
    public void AClosedWriterDoesNotStopTheRun()
    {
        var writer = new StringWriter();
        var report = new BatchReport(writer);

        writer.Dispose();

        report.Info(1, "text");
    }

    private static (BatchReport Report, StringWriter Output) Create()
    {
        var output = new StringWriter { NewLine = "\n" };

        return (new BatchReport(output), output);
    }

    private static string[] Lines(StringWriter output)
        => output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
