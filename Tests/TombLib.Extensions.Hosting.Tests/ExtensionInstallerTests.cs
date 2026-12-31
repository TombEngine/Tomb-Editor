using System.IO.Compression;
using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// Installing, replacing and removing extensions: a new one is off, one that is in use waits for a start, and what fails changes nothing.
/// </summary>
[TestClass]
public sealed class ExtensionInstallerTests
{
    [TestMethod]
    public async Task ANewExtensionIsThereAndTurnedOff_AlsoWhenTheSettingsStillNameIt()
    {
        using var rig = new ExtensionRig();

        await rig.Settings.SetTurnedOnAsync(["test.backup", "test.Other"]);
        Assert.IsTrue(Install(rig, Pack(rig, "Backup")));
        rig.Host.Find();

        FoundExtension found = rig.Host.Found.Single();

        Assert.AreEqual(("Backup", null, false, false), (found.Name, found.Problem, found.IsRemoved, rig.Host.IsTurnedOn(found)));
        Assert.AreEqual(Path.Combine(rig.Extensions.Path, "test.Backup"), found.Folder);
        CollectionAssert.AreEqual(new[] { "test.Other" }, rig.Settings.TurnedOn.ToArray());

        // From here on the choice of the user counts.
        await rig.StartAsync("test.Backup");
        Assert.AreEqual("Run it", rig.Titles.Single());
    }

    [TestMethod]
    public async Task TheOtherProgramOfTheExtension_TurnsItOffToo()
    {
        using var rig = new ExtensionRig();
        ExtensionEnvironment other = rig.Environment with { ProgramId = "WadTool" };

        Install(rig, Pack(rig, "Backup", programs: """ "TestProgram": "Backup.dll", "WadTool": "Backup.dll" """));

        CollectionAssert.AreEqual(new[] { "test.Backup" }, new ExtensionInstaller(other).TakeNew().ToArray());
        Assert.AreEqual(0, new ExtensionInstaller(other).TakeNew().Count, "It hears of it once.");
        await Task.CompletedTask;
    }

    [TestMethod]
    public async Task AnUpdateReplacesTheWholeFolder_AndTheExtensionStaysOn()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);

        File.WriteAllText(Path.Combine(folder, "old.txt"), "Of the old version.");
        await rig.Settings.SetTurnedOnAsync(["test.Backup"]);
        string file = Pack(rig, "Backup", "2.0");

        using (ExtensionPackage package = rig.Get<ExtensionInstaller>().Open(file))
            Assert.AreEqual("1.2", rig.Get<ExtensionInstaller>().FindInstalled(package)?.Version);

        Assert.IsTrue(Install(rig, file));
        rig.Host.Find();
        Assert.AreEqual((folder, "2.0", true), (rig.Host.Found.Single().Folder, rig.Host.Found.Single().Manifest!.Version, rig.Host.IsTurnedOn(rig.Host.Found.Single())), "It keeps its folder.");
        Assert.IsFalse(File.Exists(Path.Combine(folder, "old.txt")));
    }

    [TestMethod]
    public async Task AnExtensionThatRunsHere_IsReplacedWithTheNextStart()
    {
        using var rig = new ExtensionRig();

        rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);
        await rig.StartAsync("test.Backup");

        Assert.IsFalse(Install(rig, Pack(rig, "Backup", "2.0")));
        rig.Host.Find();
        Assert.AreEqual(("1.2", "2.0"), (rig.Host.Found.Single().Manifest!.Version, rig.Host.Found.Single().NextVersion));

        rig.Get<ExtensionInstaller>().ApplyChanges();
        rig.Host.Find();

        // Windows lets go of the DLL when the process ends, and the test is still the same process.
        if (OperatingSystem.IsWindows())
        {
            Assert.AreEqual(("1.2", "2.0"), (rig.Host.Found.Single().Manifest!.Version, rig.Host.Found.Single().NextVersion));

            return;
        }

        Assert.AreEqual(("2.0", null), (rig.Host.Found.Single().Manifest!.Version, rig.Host.Found.Single().NextVersion));
        AssertNothingWaits(rig);
    }

    [TestMethod]
    public void AnExtensionThatAnotherProgramUses_WaitsUntilNobodyDoes()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);
        var installer = rig.Get<ExtensionInstaller>();

        using (new FileStream(Path.Combine(folder, "Backup.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.IsFalse(Install(rig, Pack(rig, "Backup", "2.0")));
            installer.ApplyChanges();
            rig.Host.Find();
            Assert.AreEqual(("1.2", "2.0"), (rig.Host.Found.Single().Manifest!.Version, rig.Host.Found.Single().NextVersion));

            // A newer one takes the place of the one that waits.
            Assert.IsFalse(Install(rig, Pack(rig, "Backup", "3.0")));
        }

        installer.ApplyChanges();
        rig.Host.Find();
        Assert.AreEqual("3.0", rig.Host.Found.Single().Manifest!.Version);
        AssertNothingWaits(rig);
    }

    [TestMethod]
    public void WhatWaits_CanBeTakenBack()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);
        var installer = rig.Get<ExtensionInstaller>();

        using (new FileStream(Path.Combine(folder, "Backup.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Install(rig, Pack(rig, "Backup", "2.0"));

        rig.Host.Find();
        installer.Undo(rig.Host.Found.Single());
        installer.Remove(rig.Host.Found.Single(), withData: true);
        installer.Undo(rig.Host.Found.Single());
        installer.ApplyChanges();
        rig.Host.Find();
        Assert.AreEqual(("1.2", null, false), (rig.Host.Found.Single().Manifest!.Version, rig.Host.Found.Single().NextVersion, rig.Host.Found.Single().IsRemoved));
    }

    [TestMethod]
    public async Task ARemovedExtensionDoesNotStart_AndItsDataGoesOnlyWhenTheUserSaysSo()
    {
        foreach (bool withData in new[] { false, true })
        {
            using var rig = new ExtensionRig();
            string folder = rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);
            string data = Directory.CreateDirectory(Path.Combine(rig.Environment.DataFolder, "test.Backup")).FullName;
            string other = Directory.CreateDirectory(Path.Combine(rig.Environment.DataFolder, "test.Other")).FullName;
            var installer = rig.Get<ExtensionInstaller>();

            File.WriteAllText(Path.Combine(data, "notes.txt"), "Of the user.");
            rig.Host.Find();
            Assert.IsTrue(installer.HasData(rig.Host.Found.Single()));
            installer.Remove(rig.Host.Found.Single(), withData);

            using (new FileStream(Path.Combine(folder, "Backup.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                // Another program still uses it, so it is there and does not start.
                installer.ApplyChanges();
                await rig.StartAsync("test.Backup");
                Assert.IsTrue(rig.Host.Found.Single().IsRemoved);
                Assert.AreEqual((0, true, true), (rig.Titles.Length, Directory.Exists(folder), Directory.Exists(data)));
            }

            installer.ApplyChanges();
            rig.Host.Find();
            Assert.AreEqual((0, false, !withData, true), (rig.Host.Found.Count, Directory.Exists(folder), Directory.Exists(data), Directory.Exists(other)));
            AssertNothingWaits(rig);
        }
    }

    [TestMethod]
    public void AnExtensionThatIsInstalledAgain_IsNotRemoved()
    {
        using var rig = new ExtensionRig();

        rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);
        rig.Host.Find();
        rig.Get<ExtensionInstaller>().Remove(rig.Host.Found.Single(), withData: true);
        Install(rig, Pack(rig, "Backup", "2.0"));
        rig.Get<ExtensionInstaller>().ApplyChanges();
        rig.Host.Find();
        Assert.AreEqual(("2.0", false), (rig.Host.Found.Single().Manifest!.Version, rig.Host.Found.Single().IsRemoved));
    }

    [TestMethod]
    public void AnIdOfAnotherAuthor_AndAPlaceThatIsTaken_AreRefusedAndNothingChanges()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);
        string file = Pack(rig, "Backup", "2.0", author: "Somebody else");

        StringAssert.Contains(Assert.ThrowsException<InvalidDataException>(() => Install(rig, file)).Message, "another author (Someone)");

        ExtensionFolder.AddToDescription(folder, "\"id\": \"test.Moved\"");
        Directory.CreateDirectory(Path.Combine(rig.Extensions.Path, "test.Backup"));
        StringAssert.Contains(Assert.ThrowsException<InvalidDataException>(() => Install(rig, file)).Message, "in the place");

        rig.Extensions.AddDescription("Copy", ExtensionFolder.Describe("test.Moved", "Copy"));
        StringAssert.Contains(Assert.ThrowsException<InvalidDataException>(() => Install(rig, Pack(rig, "Moved", "2.0"))).Message, "Two folders");

        CollectionAssert.AreEquivalent(new[] { "Backup", "Copy", "test.Backup" }, Directory.GetFileSystemEntries(rig.Extensions.Path).Select(Path.GetFileName).ToArray());
    }

    [TestMethod]
    public void AFailedInstallation_LeavesTheVersionThatWaits()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);
        var installer = rig.Get<ExtensionInstaller>();

        using (new FileStream(Path.Combine(folder, "Backup.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.IsFalse(Install(rig, Pack(rig, "Backup", "2.0")));

            // Nothing can be read from a package that was closed.
            ExtensionPackage package = installer.Open(Pack(rig, "Backup", "3.0"));

            package.Dispose();
            Assert.ThrowsException<ObjectDisposedException>(() => installer.Install(package, []));
        }

        rig.Host.Find();
        Assert.AreEqual(("1.2", "2.0"), (rig.Host.Found.Single().Manifest!.Version, rig.Host.Found.Single().NextVersion));

        installer.ApplyChanges();
        rig.Host.Find();
        Assert.AreEqual("2.0", rig.Host.Found.Single().Manifest!.Version);
        AssertNothingWaits(rig);
    }

    [TestMethod]
    public void AnExtensionThatCannotTakeItsPlace_WaitsForTheNextStart()
    {
        using var rig = new ExtensionRig();
        string place = Path.Combine(rig.Extensions.Path, "test.Backup");
        var installer = rig.Get<ExtensionInstaller>();

        using (ExtensionPackage package = installer.Open(Pack(rig, "Backup")))
            Assert.IsFalse(installer.Install(package, TakePlace()));

        File.Delete(place);
        installer.ApplyChanges();
        rig.Host.Find();
        Assert.AreEqual((place, null), (rig.Host.Found.Single().Folder, rig.Host.Found.Single().Problem));
        AssertNothingWaits(rig);

        // The installer asks for the running extensions after it has looked at the place, and before the extension goes there.
        IEnumerable<RunningExtension> TakePlace()
        {
            File.WriteAllText(place, "Something else.");

            yield break;
        }
    }

    [TestMethod]
    public void TheNoteThatTurnsANewExtensionOff_IsThereBeforeTheExtensionWaits()
    {
        using var rig = new ExtensionRig();
        string updates = Directory.CreateDirectory(Path.Combine(rig.Extensions.Path, ".changes", "update")).FullName;

        // It cannot wait, because something else is in the way.
        File.WriteAllText(Path.Combine(updates, "test.Backup"), string.Empty);
        Assert.ThrowsException<IOException>(() => Install(rig, Pack(rig, "Backup")));

        CollectionAssert.AreEqual(new[] { "test.Backup" }, rig.Get<ExtensionInstaller>().TakeNew().ToArray());
    }

    [TestMethod]
    [DataRow("\"TestProgram\": \"Backup.dll\", \"TombEditor\": \"Backup.dll\", \"Wadtool\": \"Backup.dll\"")]
    [DataRow("\"TestProgram\": \"Backup.dll\", \"TombEditor\": \"Backup.dll\", \"WadTool\": \"bin/Backup.dll\"")]
    public async Task AnExtensionThatRunsHere_IsReplaced_AlsoWhenItsDescriptionIsWrongForAnotherProgram(string programs)
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);

        File.WriteAllText(Path.Combine(folder, "extension.json"), $$"""{ "id": "test.Backup", "name": "Backup", "version": "1.2", "author": "Someone", "programs": { {{programs}} } }""");
        await rig.StartAsync("test.Backup");
        Assert.AreEqual(1, rig.Host.Running.Count);

        // Another program knows it too, although it has nothing for that one.
        using (ExtensionPackage package = rig.Get<ExtensionInstaller>().Open(Pack(rig, "Backup", "2.0")))
            Assert.AreEqual("1.2", new ExtensionInstaller(rig.Environment with { ProgramId = "SoundTool" }).FindInstalled(package)?.Version);

        Assert.IsFalse(Install(rig, Pack(rig, "Backup", "2.0")));
        rig.Host.Find();
        Assert.AreEqual((folder, null, "2.0"), (rig.Host.Found.Single().Folder, rig.Host.Found.Single().Problem, rig.Host.Found.Single().NextVersion));
    }

    [TestMethod]
    public void AnExtensionWithAFileThatIsReadOnly_CanBeRemoved()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);
        string file = Path.Combine(folder, "notes.txt");

        File.WriteAllText(file, string.Empty);
        File.SetAttributes(file, FileAttributes.ReadOnly);
        rig.Host.Find();
        rig.Get<ExtensionInstaller>().Remove(rig.Host.Found.Single(), withData: false);
        rig.Get<ExtensionInstaller>().ApplyChanges();

        Assert.IsFalse(Directory.Exists(folder));
        AssertNothingWaits(rig);
    }

    [TestMethod]
    public void AnInstallationThatWasCutOff_GoesOnWithTheNextStart()
    {
        using var rig = new ExtensionRig();
        string changes = Path.Combine(rig.Extensions.Path, ".changes");
        string folder = rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);

        // The old version was taken away, and the new one did not come into its place.
        Install(rig, Pack(rig, "New", "2.0"));
        Directory.CreateDirectory(Path.Combine(changes, "update"));
        Directory.Move(Path.Combine(rig.Extensions.Path, "test.New"), Path.Combine(changes, "update", "test.New"));
        Directory.CreateDirectory(Path.Combine(changes, "old-1"));
        Directory.CreateDirectory(Path.Combine(changes, "unpacked-1"));

        rig.Get<ExtensionInstaller>().ApplyChanges();
        rig.Host.Find();
        CollectionAssert.AreEqual(new[] { "Backup", "New" }, rig.Host.Found.Select(static extension => extension.Name).ToArray());
        Assert.IsTrue(Directory.Exists(folder));
        AssertNothingWaits(rig);
    }

    [TestMethod]
    [Timeout(60000)]
    public async Task TwoProgramsThatInstallAtTheSameTime_TakeTurns()
    {
        using var rig = new ExtensionRig();
        string[] files = [.. Enumerable.Range(1, 6).Select(number => Pack(rig, "Backup", $"{number}.0"))];

        bool[] isThere = await Task.WhenAll(files.Select(file => Task.Run(() =>
        {
            var installer = new ExtensionInstaller(rig.Environment);

            using ExtensionPackage package = installer.Open(file);

            return installer.Install(package, []);
        })));

        rig.Host.Find();
        Assert.IsTrue(isThere.All(static done => done));
        Assert.IsNull(rig.Host.Found.Single().Problem);
        AssertNothingWaits(rig);
    }

    [TestMethod]
    [Timeout(60000)]
    public async Task WhatAnotherProgramJustMovesToThePlace_RefusesNothing()
    {
        using var rig = new ExtensionRig();
        string file = Pack(rig, "Backup", "2.0");
        string place = Path.Combine(rig.Extensions.Path, "test.Backup");
        string changes = Directory.CreateDirectory(Path.Combine(rig.Extensions.Path, ".changes")).FullName;
        Task<bool> installation;

        // The other program has the turn, and its folder has no description file yet.
        using (new FileStream(Path.Combine(changes, "lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            Directory.CreateDirectory(place);
            installation = Task.Run(() => Install(rig, file));

            Assert.AreNotSame(installation, await Task.WhenAny(installation, Task.Delay(300)), installation.Exception?.Message);
            Directory.Delete(place);
        }

        Assert.IsTrue(await installation);
        rig.Host.Find();
        Assert.AreEqual("2.0", rig.Host.Found.Single().Manifest!.Version);
    }

    private static bool Install(ExtensionRig rig, string file)
    {
        var installer = rig.Get<ExtensionInstaller>();

        using ExtensionPackage package = installer.Open(file);

        return installer.Install(package, rig.Host.Running);
    }

    private static string Pack(ExtensionRig rig, string name, string version = "1.2", string author = "Someone", string programs = "")
    {
        using var folder = new ExtensionFolder();
        string content = folder.Add(name, ExtensionFolder.OneCommand);

        File.WriteAllText(Path.Combine(content, "extension.json"), $$"""
            { "id": "test.{{name}}", "name": "{{name}}", "version": "{{version}}", "author": "{{author}}", "programs": { {{(programs.Length > 0 ? programs : $"\"TestProgram\": \"{name}.dll\"")}} } }
            """);

        string file = rig.Extensions.Path + Path.GetRandomFileName() + "." + ExtensionPackageReader.FileType;

        ZipFile.CreateFromDirectory(content, file);

        return file;
    }

    private static void AssertNothingWaits(ExtensionRig rig)
        => Assert.AreEqual(0, Directory.GetDirectories(Path.Combine(rig.Extensions.Path, ".changes"))
            .Sum(static folder => Path.GetFileName(folder) is "update" or "remove" ? Directory.GetFileSystemEntries(folder).Length : Path.GetFileName(folder) is "new" ? 0 : 1));
}
