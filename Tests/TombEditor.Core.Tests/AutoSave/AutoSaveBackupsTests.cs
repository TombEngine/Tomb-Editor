using TombEditor.AutoSave;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombEditor.Tests.AutoSave;

/// <summary>
/// The backups of the autosave: beside the level file and named after the level and the time (the date first or last), in the folder of untitled backups for a level
/// without a file, and only the oldest backups of the same level beyond the count are deleted, never the level file or another file.
/// </summary>
[TestClass]
public sealed class AutoSaveBackupsTests
{
    private static readonly DateTime s_time = new(2026, 12, 21, 10, 15, 30);

    [TestMethod]
    [DataRow(false, "MyLevel_20261221-101530.backup.prj2")]
    [DataRow(true, "20261221-101530_MyLevel.backup.prj2")]
    public void ABackupIsWrittenBesideTheLevelFile_NamedAfterTheLevelAndTheTime(bool dateFirst, string expectedName)
    {
        using var folder = new TemporaryFolder();
        Level level = LevelIn(folder.Path, "MyLevel.prj2");

        string fileName = AutoSaveBackups.Write(level, folder.Combine("Untitled"), Options(dateFirst, cleanup: false), s_time);

        Assert.AreEqual(folder.Combine(expectedName), fileName);
        Assert.IsTrue(new FileInfo(fileName).Length > 0);
    }

    [TestMethod]
    public void ALevelWithoutAFileIsBackedUpAsUntitled_InTheFolderOfUntitledBackups_WhichIsMade()
    {
        using var folder = new TemporaryFolder();
        string untitled = folder.Combine("Autosave");

        string fileName = AutoSaveBackups.Write(Level.CreateSimpleLevel(), untitled, Options(dateFirst: false, cleanup: false), s_time);

        Assert.AreEqual(Path.Combine(untitled, "Untitled_20261221-101530.backup.prj2"), fileName);
        Assert.IsTrue(File.Exists(fileName));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheOldestBackupsOfTheLevelBeyondTheCountAreDeleted_AndNoOtherFile(bool dateFirst)
    {
        using var folder = new TemporaryFolder();
        Level level = LevelIn(folder.Path, "MyLevel.prj2");
        string[] untouched = ["MyLevel.prj2", Name("OtherLevel", "20200101-000000"), "Notes.txt"];
        string[] older = [Name("MyLevel", "20250101-000000"), Name("MyLevel", "20260101-000000"), Name("MyLevel", "20260102-000000")];

        foreach (string name in untouched.Concat(older))
            File.WriteAllText(folder.Combine(name), name);

        AutoSaveBackups.Write(level, folder.Combine("Untitled"), Options(dateFirst, cleanup: true, maxCount: 2), s_time);

        string[] expected = [.. untouched, Name("MyLevel", "20260102-000000"), Name("MyLevel", "20261221-101530")];

        CollectionAssert.AreEquivalent(expected, Directory.GetFiles(folder.Path).Select(Path.GetFileName).ToArray());

        string Name(string levelName, string date)
            => (dateFirst ? date + "_" + levelName : levelName + "_" + date) + AutoSaveBackups.Extension;
    }

    [TestMethod]
    [DataRow(true, "Palace", "Lost Palace")]
    [DataRow(false, "Cave", "Cave 2")]
    public void TheBackupsOfALevelWhoseNameHoldsTheNameOfTheLevelAreKept(bool dateFirst, string levelName, string otherName)
    {
        using var folder = new TemporaryFolder();
        Level level = LevelIn(folder.Path, levelName + ".prj2");
        var options = new AutoSaveOptions(dateFirst, " ", "yyyy-MM-dd HH-mm", true, 1);

        foreach (string name in new[] { Name(otherName, "2025-01-01 10-00"), Name(otherName, "2025-01-02 10-00"), Name(levelName, "2025-01-03 10-00") })
            File.WriteAllText(folder.Combine(name), name);

        AutoSaveBackups.Write(level, folder.Combine("Untitled"), options, s_time);

        string[] expected = [Name(otherName, "2025-01-01 10-00"), Name(otherName, "2025-01-02 10-00"), Name(levelName, "2026-12-21 10-15")];

        CollectionAssert.AreEquivalent(expected, Directory.GetFiles(folder.Path).Select(Path.GetFileName).ToArray());

        string Name(string level, string date)
            => (dateFirst ? date + " " + level : level + " " + date) + AutoSaveBackups.Extension;
    }

    [TestMethod]
    public void TheBackupThatWasJustWrittenIsKept_WhenNoneAreToBeKept()
    {
        using var folder = new TemporaryFolder();
        Level level = LevelIn(folder.Path, "MyLevel.prj2");

        string fileName = AutoSaveBackups.Write(level, folder.Combine("Untitled"), Options(dateFirst: true, cleanup: true, maxCount: 0), s_time);

        Assert.IsTrue(File.Exists(fileName));
    }

    [TestMethod]
    public void ABackupHasTheDataOfTheExtensions()
    {
        using var folder = new TemporaryFolder();
        Level level = LevelIn(folder.Path, "MyLevel.prj2");

        level.ExtensionParts = ExtensionParts.None.With(new ExtensionPart("sample.notes", "Room Notes", 1, new byte[] { 1, 2 }));

        string fileName = AutoSaveBackups.Write(level, folder.Combine("Untitled"), Options(dateFirst: true, cleanup: false), s_time);
        Level backup = Prj2Loader.LoadFromPrj2(fileName, null, CancellationToken.None, new Prj2Loader.Settings());

        CollectionAssert.AreEqual(new byte[] { 1, 2 }, backup.ExtensionParts.Find("sample.notes")?.Content.ToArray());
    }

    // The level is opened with its damaged file, saved over it and opened again: it counts as whole from then on, and the backups from before the damage are the oldest.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheBackupsOfADamagedLevelTakeNoPlaceFromThoseBeforeIt(bool dateFirst)
    {
        using var folder = new TemporaryFolder();
        Level level = LevelIn(folder.Path, "MyLevel.prj2");
        AutoSaveOptions options = Options(dateFirst, cleanup: true, maxCount: 2);
        string whole = Name("MyLevel", "20250101-000000");

        File.WriteAllText(folder.Combine(whole), whole);
        level.HasDamagedData = true;

        for (int i = 0; i < 3; ++i)
            AutoSaveBackups.Write(level, folder.Combine("Untitled"), options, s_time.AddSeconds(i));

        string[] damaged = [Name("MyLevel (damaged)", "20261221-101531"), Name("MyLevel (damaged)", "20261221-101532")];

        CollectionAssert.AreEquivalent((string[])[whole, .. damaged], Files());

        level.HasDamagedData = false;
        AutoSaveBackups.Write(level, folder.Combine("Untitled"), options, s_time.AddDays(1));

        CollectionAssert.AreEquivalent((string[])[whole, .. damaged, Name("MyLevel", "20261222-101530")], Files());

        string?[] Files()
            => [.. Directory.GetFiles(folder.Path).Select(Path.GetFileName)];

        string Name(string levelName, string date)
            => (dateFirst ? date + "_" + levelName : levelName + "_" + date) + AutoSaveBackups.Extension;
    }

    private static AutoSaveOptions Options(bool dateFirst, bool cleanup, int maxCount = 10)
        => new(dateFirst, "_", "yyyyMMdd-HHmmss", cleanup, maxCount);

    private static Level LevelIn(string folder, string fileName)
    {
        Level level = Level.CreateSimpleLevel();

        level.Settings.LevelFilePath = Path.Combine(folder, fileName);

        return level;
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("AutoSaveBackupsTests").FullName;

        public string Combine(string name)
            => System.IO.Path.Combine(Path, name);

        public void Dispose()
            => Directory.Delete(Path, recursive: true);
    }
}
