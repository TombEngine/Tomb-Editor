using NLog;
using TombLib.Utils;

namespace TombLib.Tests;

/// <summary>What the start of a program does with the logs of its earlier starts (<see cref="Logging"/>).</summary>
[TestClass]
[DoNotParallelize]
public class LoggingTests
{
    [TestMethod]
    public void TheLogsOfTheLastThreeStarts_AreKept_AndABatchLogDoesNotCount()
    {
        string root = Directory.CreateTempSubdirectory("te-logging-").FullName;
        string? rootBefore = Environment.GetEnvironmentVariable(SuiteUserData.EnvironmentVariable);
        var configurationBefore = LogManager.Configuration;

        try
        {
            Environment.SetEnvironmentVariable(SuiteUserData.EnvironmentVariable, root);

            for (int start = 1; start <= 5; start++)
                Write($"start {start}", fileName: null);

            for (int build = 1; build <= 6; build++)
                Write($"build {build}", "BatchLog.txt");

            string folder = Path.GetDirectoryName(Logging.LogFileName)!;
            string log = Path.GetFileNameWithoutExtension(Logging.LogFileName);

            StringAssert.Contains(File.ReadAllText(Logging.LogFileName), "start 5");

            string[] kept = [.. Directory.GetFiles(folder, log + "*").Where(static file => file != Logging.LogFileName).Select(File.ReadAllText)];

            Assert.AreEqual(3, kept.Length, "Files: " + string.Join(", ", Directory.GetFiles(folder).Select(Path.GetFileName)));

            for (int start = 2; start <= 4; start++)
                Assert.AreEqual(1, kept.Count(text => text.Contains($"start {start}", StringComparison.Ordinal)), $"The log of start {start} is kept.");
        }
        finally
        {
            LogManager.Configuration = configurationBefore;
            Environment.SetEnvironmentVariable(SuiteUserData.EnvironmentVariable, rootBefore);
            Directory.Delete(root, recursive: true);
        }
    }

    private static void Write(string message, string? fileName)
    {
        using var logging = new Logging(LogLevel.Info, writeToFile: true, Logging.DefaultArchiveCount, [new LogEventInfo(LogLevel.Info, "Test", message)], fileName);

        LogManager.Flush();
    }
}
