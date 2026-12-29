using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// An extension of the command line: it runs beside the installed ones or in place of the one with its id, and nothing of it is stored, whatever becomes of it.
/// </summary>
[TestClass]
public sealed class ExtensionRunTests
{
    private const string CountsStarts = """
        public sealed class Entry(IExtensionOptions options, IExtensionMessages messages) : IExtension
        {
            private static readonly NumberOption s_starts = new("starts", "Starts", 0, 0, 100);

            public void Register(IExtensionRegistration registration)
            {
                registration.Add(s_starts);
                registration.Add(new ExtensionCommand("Count", "Count", async _ =>
                {
                    OptionsOutcome outcome = await options.SetAsync(s_starts, options.Get(s_starts) + 1);

                    messages.Show(outcome.Kind + " " + options.Get(s_starts));
                }));
            }
        }
        """;

    [TestMethod]
    public void TheCommandLineIsRead_AndTheRestStays()
    {
        string folder = Path.GetFullPath("Backup");

        ExtensionArguments arguments = ExtensionArguments.Parse(["level.prj2", "--extension", "Backup", "--No-Extensions", "--EXTENSION=" + folder + "\"", "-r", "--extension"]);

        CollectionAssert.AreEqual(new[] { folder, folder, "" }, arguments.Folders.ToArray());
        CollectionAssert.AreEqual(new[] { "level.prj2", "-r" }, arguments.Rest.ToArray());
        Assert.IsTrue(arguments.NoExtensions);
        Assert.AreEqual((0, 0, false), (ExtensionArguments.Parse([]).Folders.Count, ExtensionArguments.Parse([]).Rest.Count, ExtensionArguments.Parse(["--extensions"]).NoExtensions));
    }

    [TestMethod]
    public async Task ItTakesThePlaceOfTheInstalledOne_AndTheOthersRunToo()
    {
        using var rig = new ExtensionRig();
        using var work = new ExtensionFolder();
        rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);
        rig.Extensions.Add("Other", ExtensionFolder.OneCommand);
        string folder = work.Add("New", CountsStarts, id: "TEST.Backup");

        rig.Settings.Options = new Dictionary<string, string> { ["TEST.Backup/starts"] = "4" };
        rig.Host.Use(ExtensionArguments.Parse(["--extension", folder]));
        await rig.StartAsync("test.Backup", "test.Other");

        CollectionAssert.AreEquivalent(new[] { "Count", "Run it" }, rig.Titles);
        CollectionAssert.AreEqual(new[] { folder, Path.Combine(rig.Extensions.Path, "Other") }, rig.Host.Found.Select(static extension => extension.Folder).ToArray());
        CollectionAssert.AreEqual(new[] { "test.Backup", "test.Other" }, rig.Settings.TurnedOn.ToArray());

        RunningExtension running = rig.Host.Running.First(extension => extension.Folder == folder);
        await running.Commands.Single().RunAsync(new CommandRun());

        Assert.AreEqual("New: Done 5", rig.Messages.All.Single().Text);
        Assert.AreEqual(("4", "5"), (rig.Settings.Options["TEST.Backup/starts"], running.RunSettings!.Options["TEST.Backup/starts"]), "The options begin as they are stored, and a change is not.");
    }

    [TestMethod]
    public async Task WithoutTheInstalledOnes_ItIsTheOnlyOne()
    {
        using var rig = new ExtensionRig();
        using var work = new ExtensionFolder();
        rig.Extensions.Add("Other", ExtensionFolder.OneCommand);
        rig.Host.Use(ExtensionArguments.Parse(["--no-extensions", "--extension", work.Add("New", ExtensionFolder.OneCommand)]));
        await rig.StartAsync("test.Other");

        Assert.AreEqual("New", rig.Host.Running.Single().Manifest.Name);
        Assert.AreEqual((2, "test.Other"), (rig.Host.Found.Count, rig.Settings.TurnedOn.Single()), "The page still shows the other one, which stays turned on.");
    }

    [TestMethod]
    public async Task WhenItFails_NothingIsStored_AndNoMarkIsLeft()
    {
        using var rig = new ExtensionRig();
        using var work = new ExtensionFolder();
        string folder = work.Add("Backup", "public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) => throw new InvalidOperationException(\"No luck.\"); }");

        rig.Extensions.Add("Backup", ExtensionFolder.OneCommand);
        rig.Host.Use(ExtensionArguments.Parse(["--extension=" + folder]));
        await rig.StartAsync("test.Backup");

        Assert.AreEqual((0, 1, "test.Backup"), (rig.Host.Running.Count, rig.Host.Failures.Count, rig.Settings.TurnedOn.Single()), "The installed one stays turned on for the next start.");
        Assert.IsFalse(Directory.Exists(Path.Combine(rig.Extensions.Path, ".starts")));
    }

    [TestMethod]
    public void AFolderThatIsNoExtension_IsListedWithTheReason()
    {
        using var rig = new ExtensionRig();
        using var work = new ExtensionFolder();
        work.AddDescription("Elsewhere", """{ "id": "test.Elsewhere", "name": "Elsewhere", "version": "1.0", "programs": { "WadTool": "Elsewhere.dll" } }""");
        rig.Host.Use(ExtensionArguments.Parse(["--extension", Path.Combine(work.Path, "Absent"), "--extension", Path.Combine(work.Path, "Elsewhere"), "--extension"]));
        rig.Host.Find();

        Assert.AreEqual(3, rig.Host.Found.Count);
        StringAssert.Contains(rig.Host.Found[0].Problem, "There is no extension.json in the folder");
        Assert.AreEqual("It has nothing for Test Program.", rig.Host.Found[1].Problem);
        Assert.IsNotNull(rig.Host.Found[2].Problem);
    }

    [TestMethod]
    public void AnInstalledFolderOnTheCommandLine_IsListedOnce_AlsoWhenItsDescriptionIsDamaged()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.AddDescription("Mine", "{ damaged");

        rig.Host.Use(ExtensionArguments.Parse(["--extension", folder]));
        rig.Host.Find();

        FoundExtension found = rig.Host.Found.Single();

        Assert.AreEqual((folder, true), (found.Folder, found.IsForThisRun));
        StringAssert.Contains(found.Problem, "is damaged");
    }
}
