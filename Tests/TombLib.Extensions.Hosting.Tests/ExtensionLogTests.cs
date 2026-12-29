using Microsoft.Extensions.Logging;
using NLog;
using NLog.Config;
using NLog.Extensions.Logging;
using NLog.Targets;
using TestSupport;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The log of an extension: its entries have a stamp that the program sets, a flood is cut and the log says so, and what the program notices has the same stamp.
/// </summary>
[TestClass]
public sealed class ExtensionLogTests
{
    [TestMethod]
    public void AnEntryHasTheStampOfItsExtension_AndIsWrittenAsItIs()
    {
        var file = new RecordedLog();
        var logs = new ExtensionLogs(file);

        logs.For("Someone.Backup").Info("Copied {0} of {files}.");
        logs.For("Someone.Backup").Warning("Slow.");
        logs.For("Other").Error("Failed.", new IOException("No disk."));

        CollectionAssert.AreEqual(new (string, LogLevel, string)[]
        {
            ("Extension Someone.Backup", LogLevel.Information, "Copied {0} of {files}."),
            ("Extension Someone.Backup", LogLevel.Warning, "Slow."),
            ("Extension Other", LogLevel.Error, "Failed.\n    System.IO.IOException: No disk.")
        }, file.Entries);
    }

    [TestMethod]
    public void InTheFileOfTheProgram_TheStampStandsInTheColumnOfTheLogger()
    {
        // The programs write with NLog, and the column has what the layout calls the logger.
        using var log = new LogFactory();
        var file = new MemoryTarget("File") { Layout = "${logger} | ${message}" };
        var configuration = new LoggingConfiguration(log);

        configuration.AddRuleForAllLevels(file);
        log.Configuration = configuration;

        using var loggers = new NLogLoggerFactory(new NLogLoggerProvider(new NLogProviderOptions(), log));

        new ExtensionLogs(loggers).For("Someone.Backup").Info("Copied \"{files}\" 100%.");

        Assert.AreEqual("Extension Someone.Backup | Copied \"{files}\" 100%.", file.Logs.Single());
    }

    [TestMethod]
    public void ALineOfATextDoesNotLookLikeAnEntryOfTheProgram()
    {
        var file = new RecordedLog();

        new ExtensionLogs(file).For("A").Info("First\r\n[12:00:00.000  INFO] TombEditor | Second");
        new ExtensionLogs(file).For("A").Error("Failed.", new IOException("First\r\n[12:00:00.000  INFO] TombEditor | Second"));

        Assert.AreEqual("First\n    [12:00:00.000  INFO] TombEditor | Second", file.Entries[0].Text);
        Assert.AreEqual("Failed.\n    System.IO.IOException: First\n    [12:00:00.000  INFO] TombEditor | Second", file.Entries[1].Text);
    }

    [TestMethod]
    public void AFloodIsCut_AndTheLogSaysHowMuchIsMissing()
    {
        var file = new RecordedLog();
        var time = new Clock();
        var logs = new ExtensionLogs(file, time);

        Parallel.For(0, ExtensionLog.MaximumEntries + 50, _ => logs.For("Loud").Info("Again."));
        logs.For("Quiet").Info("Once.");

        Assert.AreEqual(ExtensionLog.MaximumEntries, file.Entries.Count(static entry => entry.Text == "Again."));
        Assert.AreEqual(1, file.Entries.Count(static entry => entry.Text.Contains("left out", StringComparison.Ordinal)));
        Assert.AreEqual("Once.", file.Entries[^1].Text, "Another extension is not cut.");

        time.Now += ExtensionLog.Span;
        logs.For("Loud").Info("Later.");

        Assert.AreEqual(("Extension Loud", LogLevel.Warning, "50 entries were left out."), file.Entries[^2]);
        Assert.AreEqual("Later.", file.Entries[^1].Text);
    }

    [TestMethod]
    public void AFailureThatTheProgramNotices_IsWrittenAfterAFloodToo()
    {
        var file = new RecordedLog();
        ExtensionLog log = new ExtensionLogs(file, new Clock()).For("Loud");

        for (int i = 0; i < ExtensionLog.MaximumEntries + 5; i++)
            log.Info("Again.");

        log.Fail("The command failed.");
        Assert.AreEqual("The command failed.", file.Entries[^1].Text);

        for (int i = 0; i < ExtensionLog.MaximumEntries + 5; i++)
            log.Fail("It fails without end.");

        Assert.AreEqual(ExtensionLog.MaximumEntries - 1, file.Entries.Count(static entry => entry.Text == "It fails without end."));
    }

    [TestMethod]
    public void AVeryLongTextIsCut_AndAVeryLongExceptionToo()
    {
        var file = new RecordedLog();
        var log = new ExtensionLogs(file).For("A");

        log.Info(new string('x', ExtensionLog.MaximumLength + 5));
        log.Error(string.Empty, new IOException(new string('x', ExtensionLog.MaximumLength)));

        StringAssert.EndsWith(file.Entries[0].Text, "x... (5 more characters were left out)");
        StringAssert.EndsWith(file.Entries[1].Text, $"x... ({"System.IO.IOException: ".Length} more characters were left out)");
    }

    [TestMethod]
    public async Task WhatTheProgramNotices_HasTheStampOfTheExtension()
    {
        using var rig = new ExtensionRig();
        rig.Extensions.Add("Start", "public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) => throw new InvalidOperationException(\"No start.\"); }");
        rig.Extensions.Add("Notice", """
            public sealed class Entry(IProgram program, IExtensionLog log) : IExtension
            {
                public void Register(IExtensionRegistration registration)
                {
                    log.Info("Registered.");
                    program.Ready += static _ => throw new InvalidOperationException("No notice.");
                }
            }
            """);

        await rig.StartAsync("test.Start", "test.Notice");

        FoundExtension notice = rig.Host.Found.Single(static extension => extension.Name == "Notice");

        Assert.IsFalse(rig.Host.HasFailed(notice));
        rig.Get<ExtensionProgram>().AnnounceReady();
        Assert.IsTrue(rig.Host.HasFailed(notice));

        Assert.AreEqual(("Extension test.Notice | Information | Registered.", null), Describe("Registered"));
        Assert.AreEqual(("Extension test.Start | Error | The extension Start 1.2 failed while it started.", "No start."), Describe("failed while it started"));
        Assert.AreEqual(("Extension test.Notice | Error | The extension Notice failed in a notice (ProgramNotice).", "No notice."), Describe("in a notice"));

        // The entry with its message, and the message of its exception.
        (string Entry, string? Exception) Describe(string part)
        {
            (string stamp, LogLevel level, string text) = rig.Log.Entries.Single(entry => entry.Text.Contains(part, StringComparison.Ordinal));
            string[] lines = text.Split('\n');

            return ($"{stamp} | {level} | {lines[0]}", lines.Length > 1 ? lines[1].Split(": ")[1] : null);
        }
    }

    private sealed class Clock : TimeProvider
    {
        public TimeSpan Now { get; set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
            => Now.Ticks;
    }
}
