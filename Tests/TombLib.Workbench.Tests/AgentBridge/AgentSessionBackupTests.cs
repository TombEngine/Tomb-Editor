using System.IO;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The backup of a document when an agent session starts: written next to the document (or in the untitled folder), named so the tools see a backup that belongs to the document, the
/// newest few kept, and never another file removed or a half file left behind.
/// </summary>
[TestClass]
public class AgentSessionBackupTests
{
    private string _folder = string.Empty;
    private ManualClock _clock = new(new DateTimeOffset(2026, 12, 20, 15, 30, 12, 45, TimeSpan.Zero));

    private string Document => Path.Combine(_folder, "Cellar.prj2");

    private string UntitledFolder => Path.Combine(_folder, "Untitled backups");

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "agent-backups-" + Guid.NewGuid().ToString("N"));
        _clock = new ManualClock(new DateTimeOffset(2026, 12, 20, 15, 30, 12, 45, TimeSpan.Zero));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void ABackupIsWrittenNextToTheDocument_NamedAsABackupOfIt_WithTheTimeItWasWritten()
    {
        AgentSessionBackup backups = Create();

        string path = backups.Write(Document, static target => File.WriteAllText(target, "level"));

        Assert.AreEqual(Path.Combine(_folder, "Cellar.agent-20261220-153012-045.backup.prj2"), path);
        Assert.AreEqual("level", File.ReadAllText(path));
        StringAssert.EndsWith(Path.GetFileNameWithoutExtension(path), ".backup", "TombIDE counts a .prj2 whose name ends in .backup as a backup, not as a file of the level.");
        CollectionAssert.AreEqual(new[] { path }, backups.List(Document).ToArray());
    }

    [TestMethod]
    public void ADocumentWithoutAFile_IsBackedUpInTheUntitledFolder_WhichIsCreated()
    {
        AgentSessionBackup backups = Create();

        string path = backups.Write(null, static target => File.WriteAllText(target, "level"));

        Assert.AreEqual(Path.Combine(UntitledFolder, "Untitled.agent-20261220-153012-045.backup.prj2"), path);
        Assert.IsTrue(File.Exists(path));
        CollectionAssert.AreEqual(new[] { path }, backups.List(null).ToArray());
        Assert.AreEqual(0, backups.List(Document).Count, "A document with a file has backups of its own.");
    }

    [TestMethod]
    public void TheNewestBackupsAreKept_AndOnlyOlderBackupsOfTheSameDocumentAreRemoved()
    {
        AgentSessionBackup backups = Create(keep: 2);
        string[] others =
        [
            Path.Combine(_folder, "Cellar.prj2"),
            Path.Combine(_folder, "Attic.agent-20200101-000000-000.backup.prj2"),
            Path.Combine(_folder, "2026-12-20 15-00 Cellar.backup.prj2"),
            Path.Combine(_folder, "Cellar.agent-notatime.backup.prj2"),
            Path.Combine(_folder, "Cellar.agent-20200101-000000-000.backup.wad2")
        ];

        foreach (string other in others)
            File.WriteAllText(other, "not a backup of this session");

        var written = new List<string>();

        for (int i = 0; i < 4; i++)
        {
            written.Add(backups.Write(Document, target => File.WriteAllText(target, "level " + i)));
            _clock.Advance(TimeSpan.FromMinutes(1.0));
        }

        CollectionAssert.AreEqual(new[] { written[3], written[2] }, backups.List(Document).ToArray(), "The two newest stay, the newest first.");
        Assert.IsFalse(File.Exists(written[0]));
        Assert.IsFalse(File.Exists(written[1]));

        foreach (string other in others)
            Assert.IsTrue(File.Exists(other), Path.GetFileName(other) + " is not a backup of the document from an agent session, so it stays: the document, another document's backup, a timed backup of the editor, a name without a time, another kind of file.");
    }

    [TestMethod]
    public void ABackupThatEqualsTheNewestOneIsNotKept_SoItPushesNoOlderOneOut()
    {
        AgentSessionBackup backups = Create(keep: 2);
        string good = backups.Write(Document, static target => File.WriteAllText(target, "good"));

        _clock.Advance(TimeSpan.FromMinutes(1.0));

        string newest = backups.Write(Document, static target => File.WriteAllText(target, "gone"));

        for (int i = 0; i < 6; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(1.0));

            Assert.AreEqual(newest, backups.Write(Document, static target => File.WriteAllText(target, "gone")), "The backup that is there stands for the new one.");
        }

        CollectionAssert.AreEqual(new[] { newest, good }, backups.List(Document).ToArray());

        _clock.Advance(TimeSpan.FromMinutes(1.0));

        string again = backups.Write(Document, static target => File.WriteAllText(target, "good"));

        CollectionAssert.AreEqual(new[] { again, newest }, backups.List(Document).ToArray(), "Only the newest one is compared: the last state is always the newest backup.");
    }

    [TestMethod]
    public void AClockSetBack_NeverRemovesTheBackupJustWritten()
    {
        AgentSessionBackup backups = Create(keep: 3);
        var later = new List<string>();

        for (int i = 0; i < 4; i++)
        {
            later.Add(backups.Write(Document, target => File.WriteAllText(target, "level " + i)));
            _clock.Advance(TimeSpan.FromMinutes(1.0));
        }

        _clock.Advance(TimeSpan.FromHours(-2.0));

        string written = backups.Write(Document, static target => File.WriteAllText(target, "now"));

        Assert.IsTrue(File.Exists(written), "The backup of the session stays although four backups carry a later time.");
        Assert.AreEqual("now", File.ReadAllText(written));
        CollectionAssert.AreEquivalent(new[] { later[3], later[2], written }, backups.List(Document).ToArray(), "The new backup and the newest two others stay.");
    }

    [TestMethod]
    public void TwoBackupsInOneMillisecond_AreTwoFiles()
    {
        AgentSessionBackup backups = Create();

        string first = backups.Write(Document, static target => File.WriteAllText(target, "first"));
        string second = backups.Write(Document, static target => File.WriteAllText(target, "second"));

        Assert.AreNotEqual(first, second);
        Assert.AreEqual("first", File.ReadAllText(first), "A backup never replaces another.");
        Assert.AreEqual("second", File.ReadAllText(second));
    }

    [TestMethod]
    public void AWriteThatFails_LeavesNoFile_AndKeepsTheOlderBackups()
    {
        AgentSessionBackup backups = Create(keep: 1);
        string older = backups.Write(Document, static target => File.WriteAllText(target, "level"));

        _clock.Advance(TimeSpan.FromMinutes(1.0));

        IOException failure = Assert.ThrowsException<IOException>(() => backups.Write(Document, static target =>
        {
            File.WriteAllText(target, "half a lev");

            throw new IOException("The disk is full.");
        }));

        Assert.AreEqual("The disk is full.", failure.Message);
        CollectionAssert.AreEqual(new[] { older }, backups.List(Document).ToArray(), "The half file is gone and the older backup stays.");
    }

    [TestMethod]
    public void AWriterThatWritesNothing_IsAnError_AndRemovesNothing()
    {
        AgentSessionBackup backups = Create(keep: 1);
        string older = backups.Write(Document, static target => File.WriteAllText(target, "level"));

        _clock.Advance(TimeSpan.FromMinutes(1.0));

        Assert.ThrowsException<InvalidOperationException>(() => backups.Write(Document, static _ => { }));
        CollectionAssert.AreEqual(new[] { older }, backups.List(Document).ToArray());
    }

    [TestMethod]
    public void ARelativeDocumentPathIsRefused()
        => Assert.ThrowsException<ArgumentException>(() => Create().Write("Cellar.prj2", static target => File.WriteAllText(target, "level")));

    private AgentSessionBackup Create(int keep = AgentSessionBackup.DefaultKeep)
        => new(".prj2", UntitledFolder, keep, _clock);

    // A clock that stands still until the test moves it, in a time zone without an offset, so the local time of the names is the time of the test.
    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow()
            => _now;

        public void Advance(TimeSpan time)
            => _now += time;
    }
}
