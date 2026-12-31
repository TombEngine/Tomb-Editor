using System.IO.Compression;
using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The extensions that come with the program: they are off at first, nothing is written into their folder, and the user can install another version.
/// </summary>
[TestClass]
public sealed class SuppliedExtensionTests
{
    [TestMethod]
    public async Task ItIsOffUntilTheUserTurnsItOn_AndItsFolderStaysAsItIs()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Supplied.Add("Links", ExtensionFolder.OneCommand);
        string[] files = List(rig.Supplied.Path);

        rig.Extensions.Add("Own", ExtensionFolder.OneCommand);

        foreach (string file in Directory.GetFiles(folder))
            File.SetAttributes(file, FileAttributes.ReadOnly);

        await rig.StartAsync();
        CollectionAssert.AreEqual(new[] { ("Links", true), ("Own", false) }, rig.Host.Found.Select(static extension => (extension.Name, extension.IsSupplied)).ToArray());
        Assert.AreEqual(0, rig.Host.Running.Count);

        await rig.StartAsync("test.Links");
        Assert.AreEqual(folder, rig.Host.Running.Single().Folder);
        CollectionAssert.AreEqual(files, List(rig.Supplied.Path));

        foreach (string file in Directory.GetFiles(folder))
            File.SetAttributes(file, FileAttributes.Normal);
    }

    [TestMethod]
    public async Task OneThatTheUserInstallsWithTheSameId_Counts_UntilItIsRemoved()
    {
        using var rig = new ExtensionRig();
        string supplied = rig.Supplied.Add("Links", ExtensionFolder.OneCommand);
        string[] files = List(rig.Supplied.Path);
        var installer = rig.Get<ExtensionInstaller>();

        await rig.Settings.SetTurnedOnAsync(["test.Links"]);
        Install("Somebody else", "belongs to the installed extension Links of another author (Someone)");
        Assert.IsTrue(rig.Host.Found.Single().IsSupplied);

        Install("Someone");

        FoundExtension own = rig.Host.Found.Single();
        Assert.AreEqual((false, "2.0"), (own.IsSupplied, own.Manifest!.Version));
        Assert.IsFalse(rig.Host.IsTurnedOn(own), "It is new.");

        // The one that comes with the program does not take over its notes, although the folders have the same name.
        installer.Remove(own, withData: true);
        Directory.Move(supplied, Path.Combine(rig.Supplied.Path, Path.GetFileName(own.Folder)));
        rig.Host.Find();
        Assert.IsTrue(rig.Host.Found.Single().IsRemoved);

        Directory.Delete(own.Folder, recursive: true);
        rig.Host.Find();
        Assert.AreEqual((true, false, "1.2"), (rig.Host.Found.Single().IsSupplied, rig.Host.Found.Single().IsRemoved, rig.Host.Found.Single().Manifest!.Version));

        installer.ApplyChanges();
        rig.Host.Find();
        Assert.IsTrue(rig.Host.Found.Single().IsSupplied);
        Assert.AreEqual(files.Length, List(rig.Supplied.Path).Length);

        void Install(string author, string? refusal = null)
        {
            using var content = new ExtensionFolder();
            string folder = content.Add("Links", ExtensionFolder.OneCommand);
            string file = Path.Combine(content.Path, "Links." + ExtensionPackageReader.FileType);

            ExtensionFolder.AddToDescription(folder, $"\"version\": \"2.0\", \"author\": \"{author}\"");
            ZipFile.CreateFromDirectory(folder, file);

            using (ExtensionPackage package = installer.Open(file))
            {
                if (refusal is null)
                    Assert.IsTrue(installer.Install(package, rig.Host.Running));
                else
                    StringAssert.Contains(Assert.ThrowsException<InvalidDataException>(() => installer.Install(package, rig.Host.Running)).Message, refusal);
            }

            rig.Host.Find();
        }
    }

    [TestMethod]
    public async Task OneThatIsDamaged_LeavesTheOthers_AndAMissingFolderIsNoProblem()
    {
        using var rig = new ExtensionRig();
        rig.Extensions.Add("Own", ExtensionFolder.OneCommand);
        rig.Supplied.AddDescription("Damaged", "{");
        File.WriteAllText(Path.Combine(rig.Supplied.AddDescription("Broken", ExtensionFolder.Describe("test.Broken", "Broken")), "Broken.dll"), "This is no DLL.");
        rig.Supplied.AddDescription("Other", """{ "id": "test.Other", "name": "Other", "version": "1.0", "programs": { "WadTool": "Other.dll" } }""");

        await rig.StartAsync("test.Own", "test.Broken");
        CollectionAssert.AreEqual(new[] { ("Broken", true), ("Damaged", true), ("Own", false) }, rig.Host.Found.Select(static extension => (extension.Name, extension.Problem is not null)).ToArray());
        CollectionAssert.AreEqual(new[] { "Run it" }, rig.Titles);

        Directory.Delete(rig.Supplied.Path, recursive: true);
        rig.Host.Find();
        Assert.AreEqual("Own", rig.Host.Found.Single().Name);
        Directory.CreateDirectory(rig.Supplied.Path);
    }

    private static string[] List(string folder)
        => [.. Directory.GetFileSystemEntries(folder, "*", SearchOption.AllDirectories)];
}
