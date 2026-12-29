using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The guard against an extension that ends the program while it starts: it is blocked in that program alone, and nothing else that ends or runs beside it blocks one.
/// </summary>
[TestClass]
public sealed class ExtensionStartMarksTests
{
    // Tells that it is in the middle of its start, and waits there.
    private const string SlowStart = """
        public sealed class Entry : IExtension
        {
            public void Register(IExtensionRegistration registration)
            {
                ((ManualResetEventSlim)AppDomain.CurrentDomain.GetData("inside")).Set();
                ((ManualResetEventSlim)AppDomain.CurrentDomain.GetData("goOn")).Wait();
            }
        }
        """;

    [TestMethod]
    public async Task AnExtensionThatEndedTheProgram_DoesNotStart_AndTheOthersDo()
    {
        using var rig = new ExtensionRig();
        rig.Extensions.Add("Bad", ExtensionFolder.OneCommand);
        rig.Extensions.Add("Good", ExtensionFolder.OneCommand);
        LeaveMark(rig, "test.Bad\n1.2");

        CollectionAssert.AreEqual(new[] { "test.Bad" }, Marks(rig).BlockCrashed().ToArray());
        await rig.StartAsync("test.Bad", "test.Good");

        Assert.AreEqual("Good", rig.Host.Running.Single().Manifest.Name);
        Assert.AreEqual((true, "Test Program ended while the extension started the last time."), (rig.Host.Found[0].IsBlocked, rig.Host.Found[0].Problem));
        CollectionAssert.AreEqual(new[] { "test.Bad", "test.Good" }, rig.Settings.TurnedOn.ToArray(), "It stays turned on, so it starts when the user tries it again.");
        Assert.AreEqual(0, rig.Host.Failures.Count);

        // The next start knows it still, and does not tell it as new.
        Assert.AreEqual(0, Marks(rig).BlockCrashed().Count);
        rig.Host.Find();
        Assert.IsTrue(rig.Host.Found[0].IsBlocked);

        Marks(rig).Unblock(rig.Host.Found[0]);
        rig.Host.Find();
        Assert.IsNull(rig.Host.Found[0].Problem);
    }

    [TestMethod]
    public void AnotherVersion_AndAnotherProgram_AreNotBlocked()
    {
        using var rig = new ExtensionRig();
        rig.Extensions.Add("Bad", ExtensionFolder.OneCommand);
        LeaveMark(rig, "test.Bad\n1.1");
        Marks(rig).BlockCrashed();
        rig.Host.Find();
        Assert.IsFalse(rig.Host.Found.Single().IsBlocked);

        LeaveMark(rig, "test.Bad\n1.2");
        Assert.AreEqual(0, new ExtensionStartMarks(rig.Environment with { ProgramId = "WadTool" }).BlockCrashed().Count);
        rig.Host.Find();
        Assert.IsFalse(rig.Host.Found.Single().IsBlocked, "Nobody has looked for it in this program yet.");
    }

    [TestMethod]
    [Timeout(60000)]
    public async Task WhileAnExtensionOfTheCommandLineStarts_TheMarkDoesNotNameTheOneBeforeIt()
    {
        using var rig = new ExtensionRig();
        using var work = new ExtensionFolder();
        (ManualResetEventSlim inside, ManualResetEventSlim goOn) = PrepareSlowStart();

        rig.Extensions.Add("Giver", ExtensionFolder.OneCommand);
        string folder = work.Add("Mine", SlowStart);
        ExtensionFolder.AddToDescription(folder, "\"uses\": [ { \"id\": \"test.Giver\", \"version\": \"1.2\" } ]");
        rig.Host.Use(ExtensionArguments.Parse(["--extension", folder]));

        Task start = Task.Run(() => rig.StartAsync("test.Giver"));

        inside.Wait();
        Assert.AreEqual(0, new FileInfo(GetMarks(rig).Single()).Length, "The author can end the program here, and the giver is not blocked.");
        goOn.Set();
        await start;
        CollectionAssert.AreEqual(new[] { "Giver", "Mine" }, rig.Host.Running.Select(static running => running.Manifest.Name).ToArray());
    }

    [TestMethod]
    [Timeout(60000)]
    public async Task WhileAnExtensionStarts_TheMarkHasItsId_AndAnotherProgramBesideItBlocksNothing()
    {
        using var rig = new ExtensionRig();
        (ManualResetEventSlim inside, ManualResetEventSlim goOn) = PrepareSlowStart();

        rig.Extensions.Add("Slow", SlowStart);

        Task start = Task.Run(() => rig.StartAsync("test.Slow"));

        inside.Wait();
        Assert.AreEqual(1, GetMarks(rig).Length);
        Assert.AreEqual("test.Slow\n1.2".Length, new FileInfo(GetMarks(rig)[0]).Length);
        Assert.AreEqual(0, new ExtensionStartMarks(rig.Environment).BlockCrashed().Count, "The other program runs.");
        goOn.Set();
        await start;

        Assert.AreEqual(1, rig.Host.Running.Count);
        Assert.AreEqual(0, GetMarks(rig).Length);
        Assert.AreEqual(0, Marks(rig).BlockCrashed().Count, "All have started, and whatever ends the program later is no failure of the start.");
    }

    [TestMethod]
    public async Task AnExtensionThatThrows_IsAFailureAndNoCrash()
    {
        using var rig = new ExtensionRig();
        rig.Extensions.Add("Bad", "public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) => throw new InvalidOperationException(\"No luck.\"); }");
        await rig.StartAsync("test.Bad");

        Assert.AreEqual(1, rig.Host.Failures.Count);
        Assert.AreEqual((0, 0), (GetMarks(rig).Length, Marks(rig).BlockCrashed().Count));
    }

    [TestMethod]
    public void AMarkThatIsEmptyOrDamaged_BlocksNothingAndGoes()
    {
        using var rig = new ExtensionRig();

        foreach (string content in new[] { "", "test.Bad", "../test\n1.0", "a\nb\nc" })
        {
            LeaveMark(rig, content);
            Assert.AreEqual(0, Marks(rig).BlockCrashed().Count, content);
            Assert.AreEqual(0, GetMarks(rig).Length, content);
        }
    }

    [TestMethod]
    public void TheMarkIsHeldWhileTheProgramRuns_AndHasTheNewestIdAlone()
    {
        using var rig = new ExtensionRig();
        var manifest = new ExtensionManifest("test.Bad", "Bad", "1.2", "", "", "Bad.dll");
        ExtensionStartMarks.StartMark mark = Marks(rig).Begin();

        Assert.AreEqual(0, Directory.GetFileSystemEntries(rig.Extensions.Path).Length, "Nothing is written before an extension starts.");
        mark.Set(manifest);
        mark.Set(manifest with { Id = "test.B" });

        string file = GetMarks(rig).Single();

        Assert.ThrowsException<IOException>(() => File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None));
        Assert.AreEqual("test.B\n1.2".Length, new FileInfo(file).Length, "Nothing of the longer id before it stays.");
        mark.Clear();
        Assert.AreEqual(0, new FileInfo(file).Length);
        mark.Set(manifest);
        Assert.AreEqual("test.Bad\n1.2".Length, new FileInfo(file).Length);
        mark.Dispose();
        Assert.AreEqual(0, GetMarks(rig).Length);
    }

    [TestMethod]
    public async Task WithoutAFolderToWriteIn_TheExtensionsStartAllTheSame()
    {
        using var rig = new ExtensionRig();
        rig.Extensions.Add("Good", ExtensionFolder.OneCommand);
        File.WriteAllText(Path.Combine(rig.Extensions.Path, ".starts"), "This is no folder.");

        Assert.AreEqual(0, Marks(rig).BlockCrashed().Count);
        await rig.StartAsync("test.Good");
        Assert.AreEqual(1, rig.Host.Running.Count);
    }

    private static (ManualResetEventSlim Inside, ManualResetEventSlim GoOn) PrepareSlowStart()
    {
        var inside = new ManualResetEventSlim();
        var goOn = new ManualResetEventSlim();

        AppDomain.CurrentDomain.SetData("inside", inside);
        AppDomain.CurrentDomain.SetData("goOn", goOn);

        return (inside, goOn);
    }

    private static ExtensionStartMarks Marks(ExtensionRig rig)
        => rig.Get<ExtensionStartMarks>();

    private static string[] GetMarks(ExtensionRig rig)
        => Directory.GetFiles(Path.Combine(rig.Extensions.Path, ".starts", ExtensionFolder.Program), "*.mark");

    private static void LeaveMark(ExtensionRig rig, string content)
        => File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(rig.Extensions.Path, ".starts", ExtensionFolder.Program)).FullName, Guid.NewGuid().ToString("N") + ".mark"), content);
}
