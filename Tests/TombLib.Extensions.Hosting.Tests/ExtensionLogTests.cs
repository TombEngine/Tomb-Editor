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
        var exception = new IOException("No disk.");

        logs.For("Someone.Backup").Info("Copied {0} of {files}.");
        logs.For("Someone.Backup").Warning("Slow.");
        logs.For("Other").Error("Failed.", exception);

        CollectionAssert.AreEqual(new (string, LogLevel, string, Exception?)[]
        {
            ("Extension Someone.Backup", LogLevel.Information, "Copied {0} of {files}.", null),
            ("Extension Someone.Backup", LogLevel.Warning, "Slow.", null),
            ("Extension Other", LogLevel.Error, "Failed.", exception)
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

        Assert.AreEqual("First\n    [12:00:00.000  INFO] TombEditor | Second", file.Entries.Single().Text);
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

        Assert.AreEqual(("Extension Loud", LogLevel.Warning, "50 entries were left out.", null), file.Entries[^2]);
        Assert.AreEqual("Later.", file.Entries[^1].Text);
    }

    [TestMethod]
    public void AVeryLongTextIsCut()
    {
        var file = new RecordedLog();

        new ExtensionLogs(file).For("A").Info(new string('x', ExtensionLog.MaximumLength + 5));

        StringAssert.EndsWith(file.Entries.Single().Text, "x... (5 more characters were left out)");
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

        Assert.AreEqual("Extension test.Notice | Information | Registered. | ", Describe("Registered"));
        Assert.AreEqual("Extension test.Start | Error | The extension Start 1.2 failed while it started. | No start.", Describe("failed while it started"));
        Assert.AreEqual("Extension test.Notice | Error | The extension Notice failed in a notice (ProgramNotice). | No notice.", Describe("in a notice"));

        string Describe(string part)
        {
            (string stamp, LogLevel level, string text, Exception? exception) = rig.Log.Entries.Single(entry => entry.Text.Contains(part, StringComparison.Ordinal));

            return $"{stamp} | {level} | {text} | {exception?.Message}";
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
