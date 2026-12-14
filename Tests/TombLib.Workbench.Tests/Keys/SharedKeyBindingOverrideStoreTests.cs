using System.IO;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.OverrideEntries;
using Nickelony.Toolkit.Settings.KeyBindings;
using TombLib.Workbench.Keys;

namespace TombLib.Workbench.Tests.Keys;

/// <summary>
/// The store of the shortcut overrides that several processes can write: a save merges with what the file holds, a refused file stays as it is, and the turn on the file is exclusive.
/// </summary>
[TestClass]
public class SharedKeyBindingOverrideStoreTests
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "shared-keys-" + Guid.NewGuid().ToString("N"));

    [TestInitialize]
    public void CreateFolder()
        => Directory.CreateDirectory(_folder);

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public async Task ASaveMergesWithWhatAnotherProcessWroteMeanwhile()
    {
        string file = Path.Combine(_folder, "keys.json");
        var first = new SharedKeyBindingOverrideStore(file);
        var second = new SharedKeyBindingOverrideStore(file);

        // Both processes read the empty file.
        await first.LoadAsync();
        await second.LoadAsync();

        Assert.IsTrue(await first.SaveAsync(Overrides(("Undo", "F9"))));
        Assert.IsTrue(await second.SaveAsync(Overrides(("Redo", "F10"))), "The second process saves its own change and not the first one's picture of the file.");

        KeyBindingOverrides saved = await new SharedKeyBindingOverrideStore(file).LoadAsync();

        CollectionAssert.AreEquivalent(new[] { "Undo", "Redo" }, saved.Entries.Select(static entry => entry.CommandId).ToArray(), "Neither change is lost.");
    }

    [TestMethod]
    public async Task ARefusedFileStaysAsItIsAndNoSaveWritesOverIt()
    {
        string file = Path.Combine(_folder, "keys.json");

        File.WriteAllText(file, "this is not json");

        var store = new SharedKeyBindingOverrideStore(file);
        KeyBindingOverrides loaded = await store.LoadAsync();

        Assert.AreEqual(0, loaded.Entries.Count, "The defaults apply.");
        Assert.IsNotNull(store.RejectionReason);
        Assert.IsFalse(await store.SaveAsync(Overrides(("Undo", "F9"))));
        Assert.AreEqual("this is not json", File.ReadAllText(file));
    }

    [TestMethod]
    public async Task AFileThatIsFixedIsReadAgainAndTheReasonGoes()
    {
        string file = Path.Combine(_folder, "keys.json");

        File.WriteAllText(file, "this is not json");

        var store = new SharedKeyBindingOverrideStore(file);

        await store.LoadAsync();
        File.Delete(file);

        Assert.AreEqual(0, (await store.LoadAsync()).Entries.Count);
        Assert.IsNull(store.RejectionReason);

        // The key service accepts the reload, and the saves are open.
        store.LiftRejection();

        Assert.IsTrue(await store.SaveAsync(Overrides(("Undo", "F9"))));
    }

    [TestMethod]
    public async Task AReloadThatIsCanceledIsNoReloadToJudge_AndTwoReloadsAreJudgedOneByOne()
    {
        string file = Path.Combine(_folder, "keys.json");
        var store = new CancelingStore(file);

        await store.LoadAsync();

        // A canceled reload has nothing to wait for.
        store.CancelNextLoad = true;

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => store.LoadAsync());
        Assert.IsTrue(await store.SaveAsync(Overrides(("Undo", "F9"))));

        // Two reloads are under way; the verdict of the first does not open the saves of the second.
        _ = await store.LoadAsync();
        _ = await store.LoadAsync();
        store.LiftRejection();

        Assert.IsFalse(await store.SaveAsync(Overrides(("Undo", "F10"))), "The second reload is not judged yet.");

        store.AbandonReload();

        Assert.IsTrue(await store.SaveAsync(Overrides(("Undo", "F10"))));
    }

    [TestMethod]
    public async Task AToolCanMigrateTheFileOnceItIsRead_UnderTheTurn()
    {
        string file = Path.Combine(_folder, "keys.json");
        var store = new MigratingStore(file);

        await store.LoadAsync();

        Assert.AreEqual(1, store.Migrations);
        Assert.IsTrue(store.TurnWasHeldDuringTheMigration, "The turn on the file is taken while the tool migrates.");
    }

    [TestMethod]
    public async Task TheTurnOnAFileIsExclusiveUntilItIsGivenBack()
    {
        string file = Path.Combine(_folder, "keys.json");

        using (await ProcessFileTurn.AcquireAsync(file))
        {
            await Assert.ThrowsExceptionAsync<IOException>(() => ProcessFileTurn.AcquireAsync(file, TimeSpan.FromMilliseconds(100)));
        }

        using IDisposable again = await ProcessFileTurn.AcquireAsync(file, TimeSpan.FromMilliseconds(100));
    }

    [TestMethod]
    public async Task AWaitForTheTurnThatIsCanceledEndsAsACancellation_AndAFolderThatRefusesALockFileIsAnIoError()
    {
        string file = Path.Combine(_folder, "keys.json");

        using (await ProcessFileTurn.AcquireAsync(file))
        {
            using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

            await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => ProcessFileTurn.AcquireAsync(file, TimeSpan.FromSeconds(30), source.Token));
        }

        // The folder of the file is a file: no lock file can be made, which is not "another instance holds the file".
        string blocker = Path.Combine(_folder, "blocker");

        File.WriteAllText(blocker, "x");

        IOException failure = await Assert.ThrowsExceptionAsync<IOException>(() => ProcessFileTurn.AcquireAsync(Path.Combine(blocker, "keys.json"), TimeSpan.FromMilliseconds(200)));

        StringAssert.Contains(failure.Message, "cannot be locked");
    }

    private static KeyBindingOverrides Overrides(params (string Command, string Key)[] entries)
    {
        var overrides = new KeyBindingOverrides();

        foreach ((string command, string key) in entries)
        {
            var entry = new KeyBindingOverrideEntry { CommandId = command };
            var chord = new KeyBindingOverrideChord();

            chord.Strokes.Add(new KeyBindingOverrideStroke { KeyName = key, Modifiers = string.Empty });
            entry.Bindings.Add(chord);
            overrides.Entries.Add(entry);
        }

        return overrides;
    }

    private sealed class CancelingStore(string file) : SharedKeyBindingOverrideStore(file)
    {
        public bool CancelNextLoad { get; set; }

        protected override Task OnLoadedAsync(JsonKeyBindingOverrideStore store, KeyBindingOverrides loaded, CancellationToken cancellationToken)
        {
            if (!CancelNextLoad)
                return Task.CompletedTask;

            CancelNextLoad = false;

            throw new OperationCanceledException();
        }
    }

    private sealed class MigratingStore(string file) : SharedKeyBindingOverrideStore(file)
    {
        public int Migrations { get; private set; }

        public bool TurnWasHeldDuringTheMigration { get; private set; }

        protected override async Task OnLoadedAsync(JsonKeyBindingOverrideStore store, KeyBindingOverrides loaded, CancellationToken cancellationToken)
        {
            Migrations++;

            try
            {
                using IDisposable other = await ProcessFileTurn.AcquireAsync(FilePath, TimeSpan.FromMilliseconds(50), cancellationToken);
            }
            catch (IOException)
            {
                TurnWasHeldDuringTheMigration = true;
            }
        }
    }
}
