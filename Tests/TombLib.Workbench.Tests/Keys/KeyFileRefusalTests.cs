using System.IO;
using System.Text.RegularExpressions;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.OverrideEntries;
using Nickelony.Toolkit.Settings.KeyBindings;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Keys;

/// <summary>
/// A key file that parses but that the key service refuses (a key on two commands, a schema that it does not read) costs the user the customized keys, never the shortcuts (DECISIONS H.30): the default keys
/// apply, the reason is exposed, and saves are refused until the file is read again. This holds for every store, and a file that cannot be opened now keeps the keys in force.
/// </summary>
[TestClass]
public partial class KeyFileRefusalTests
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "key-file-refusal-" + Guid.NewGuid().ToString("N"));

    [TestInitialize]
    public void CreateFolder()
        => Directory.CreateDirectory(_folder);

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public async Task AKeyOnTwoCommandsInTheFileLeavesTheDefaultsInForce_ForTheSharedStore()
    {
        string file = await WriteAsync(("build.run", "F12"), ("edit.comment", "F12"));
        var store = new SharedKeyBindingOverrideStore(file);

        WorkbenchKeyBindings keys = await CreateKeysAsync(store);

        Assert.AreEqual("F5", keys.GetDisplayText("build.run"), "The default keys apply.");
        Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(KeyTestKit.F5));
        Assert.IsNotNull(keys.RejectionReason, "The reason is exposed for the shared store too.");
        Assert.AreEqual(keys.RejectionReason, store.RejectionReason);
        Assert.AreNotEqual(KeyBindingOutcome.Succeeded, await keys.ApplyAsync("build.run", [new KeyChord(KeyTestKit.F6)], KeyBindingConflictPolicy.Reject), "Saves are refused while the file is refused.");
        Assert.IsTrue(File.ReadAllText(file).Contains("edit.comment", StringComparison.Ordinal), "The file stays as the user wrote it.");
    }

    [TestMethod]
    public async Task AKeyOnTwoCommandsInTheFileLeavesTheDefaultsInForce_ForAnyOtherStore()
    {
        var store = new MemoryOverrideStore();

        await store.SaveAsync(Overrides(("build.run", "F12"), ("edit.comment", "F12")), CancellationToken.None);

        WorkbenchKeyBindings keys = await CreateKeysAsync(store);

        Assert.AreEqual("F5", keys.GetDisplayText("build.run"));
        Assert.IsNotNull(keys.RejectionReason, "A store with no way to refuse saves still has the reason shown.");
    }

    [TestMethod]
    public async Task ASchemaThatThisProgramDoesNotReadLeavesTheDefaultsInForce()
    {
        string file = await WriteAsync(("build.run", "F12"));

        File.WriteAllText(file, Regex.Replace(File.ReadAllText(file), "\"version\"\\s*:\\s*\\d+", "\"version\": 99", RegexOptions.IgnoreCase));

        WorkbenchKeyBindings keys = await CreateKeysAsync(new SharedKeyBindingOverrideStore(file));

        Assert.AreEqual("F5", keys.GetDisplayText("build.run"));
        Assert.IsNotNull(keys.RejectionReason);
    }

    [TestMethod]
    public async Task AReloadThatTheServiceRefusesMarksTheFileRefused_AndAFixedFileClearsIt()
    {
        string file = await WriteAsync(("build.run", "F12"));
        var store = new SharedKeyBindingOverrideStore(file);
        WorkbenchKeyBindings keys = await CreateKeysAsync(store);

        Assert.AreEqual("F12", keys.GetDisplayText("build.run"));
        Assert.IsNull(keys.RejectionReason);

        // Another instance writes a file with one key on two commands.
        await WriteAsync(("build.run", "F12"), ("edit.comment", "F12"));

        Assert.AreEqual(KeyBindingOutcome.InvalidOverrides, await keys.ReloadAsync());
        Assert.IsNotNull(keys.RejectionReason, "A refused reload is not only logged.");
        Assert.AreEqual("F12", keys.GetDisplayText("build.run"), "The keys in force stay.");
        Assert.AreNotEqual(KeyBindingOutcome.Succeeded, await keys.ApplyAsync("edit.comment", [new KeyChord(KeyTestKit.F7)], KeyBindingConflictPolicy.Reject), "No save writes over the refused file.");

        await WriteAsync(("build.run", "F12"));

        Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.ReloadAsync());
        Assert.IsNull(keys.RejectionReason);
    }

    [TestMethod]
    public async Task AFileThatCannotBeOpenedNowKeepsTheKeysInForce()
    {
        string file = await WriteAsync(("build.run", "F12"));
        var store = new SharedKeyBindingOverrideStore(file);
        WorkbenchKeyBindings keys = await CreateKeysAsync(store);

        // A backup tool holds the file without sharing.
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.ReloadAsync(), "The reload applies the keys that were in force.");
            Assert.AreEqual("F12", keys.GetDisplayText("build.run"));
            Assert.IsNull(keys.RejectionReason, "A file that is held for a moment is no refused file.");
        }
    }

    [TestMethod]
    public async Task AFileThatCannotBeOpenedNowGivesBackTheKeysInForce_SoALaterSaveDoesNotTakeBackTheChangeOfAnotherInstance()
    {
        string file = Path.Combine(_folder, "keys.json");
        var first = new SharedKeyBindingOverrideStore(file);
        var second = new SharedKeyBindingOverrideStore(file);

        await first.LoadAsync();
        await second.LoadAsync();

        // The second instance gives its key to one command, the first saves a key of its own, and the second moves its key to another command.
        Assert.IsTrue(await second.SaveAsync(Overrides(("edit.comment", "F12"))));
        Assert.IsTrue(await first.SaveAsync(Overrides(("build.run", "F6"))));
        Assert.IsTrue(await second.SaveAsync(Overrides(("edit.cut", "F12"))));

        KeyBindingOverrides inForce;

        // A backup tool holds the file when the first instance reads it again, so the keys in force are the ones that it last read or wrote.
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            inForce = await first.LoadAsync();

        CollectionAssert.AreEqual(new[] { "build.run" }, inForce.Entries.Select(static entry => entry.CommandId).ToArray());

        KeyBindingOverrides next = inForce.Clone();

        next.Entries.AddRange(Overrides(("view.problems", "F11")).Entries);

        Assert.IsTrue(await first.SaveAsync(next));

        KeyBindingOverrides saved = await new SharedKeyBindingOverrideStore(file).LoadAsync();

        CollectionAssert.AreEquivalent(new[] { "build.run", "edit.cut", "view.problems" }, saved.Entries.Select(static entry => entry.CommandId).ToArray(), "The move of the other instance is not taken back.");
    }

    [TestMethod]
    public async Task AFileThatCannotBeParsedAfterAGoodReadKeepsTheKeysInForce_AndRefusesEverySaveUntilItIsReadAgain()
    {
        string file = await WriteAsync(("build.run", "F12"));
        var store = new SharedKeyBindingOverrideStore(file);

        await store.LoadAsync();
        File.WriteAllText(file, "{ \"version\": 1, \"entries\": [ ");

        KeyBindingOverrides inForce = await store.LoadAsync();

        Assert.AreEqual(1, inForce.Entries.Count, "The keys that were in force stay in force, as for a file that the service refuses.");
        Assert.IsNotNull(store.RejectionReason);
        Assert.IsFalse(await store.SaveAsync(Overrides(("edit.comment", "F11"))), "The file stays as the user wrote it.");
        Assert.AreEqual("{ \"version\": 1, \"entries\": [ ", File.ReadAllText(file));

        // The user fixes the file (the store of the Toolkit never writes over a file it cannot parse, so the fix is a new file).
        File.Delete(file);
        await WriteAsync(("build.run", "F12"));
        _ = await store.LoadAsync();

        Assert.IsNull(store.RejectionReason, "A load that reads the file lifts the refusal of the store.");
    }

    [TestMethod]
    public async Task TheReasonOfARefusedReloadIsTheBareReasonOfTheService_AsTheStartGivesIt()
    {
        string duplicate = Path.Combine(_folder, "duplicate.json");

        await JsonKeyBindingOverrideStore.Create(duplicate).SaveAsync(Overrides(("build.run", "F12"), ("edit.comment", "F12")), CancellationToken.None);

        WorkbenchKeyBindings atStart = await CreateKeysAsync(new SharedKeyBindingOverrideStore(duplicate));

        string file = await WriteAsync(("build.run", "F12"));
        WorkbenchKeyBindings keys = await CreateKeysAsync(new SharedKeyBindingOverrideStore(file));

        await WriteAsync(("build.run", "F12"), ("edit.comment", "F12"));

        Assert.AreEqual(KeyBindingOutcome.InvalidOverrides, await keys.ReloadAsync());
        Assert.IsNotNull(keys.RejectionReason);
        Assert.IsTrue(keys.RejectionReason.Contains("edit.comment", StringComparison.Ordinal) && keys.RejectionReason.Contains("build.run", StringComparison.Ordinal), keys.RejectionReason);
        Assert.AreEqual(atStart.RejectionReason, keys.RejectionReason, "A refusal at the start and one at a reload are worded alike, with no log sentence around the reason.");
    }

    [TestMethod]
    public async Task AFileThatTheStoreOfTheToolkitCouldNotOpenAtTheStartIsReadByTheNextReload()
    {
        string file = await WriteAsync(("build.run", "F12"));
        JsonKeyBindingOverrideStore store = JsonKeyBindingOverrideStore.Create(file);
        WorkbenchKeyBindings keys;

        // A backup tool holds the file when the program starts.
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            keys = await CreateKeysAsync(store);

        Assert.AreEqual("F5", keys.GetDisplayText("build.run"), "The default keys apply while the file is held.");

        // The file was no refused file, so the reload reads it.
        Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.ReloadAsync());
        Assert.IsNull(keys.RejectionReason);
        Assert.AreEqual("F12", keys.GetDisplayText("build.run"), "The keys come from the file.");
    }

    [TestMethod]
    public async Task AReloadWhoseCallerStopsWaitingGivesCanceledToThatCallerAndLeavesTheSavesOpen()
    {
        string file = await WriteAsync(("build.run", "F12"));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new HookedStore(file, async (load, _) =>
        {
            if (load != 2)
                return;

            entered.SetResult();
            await release.Task;
        });
        WorkbenchKeyBindings keys = await CreateKeysAsync(store);
        using var source = new CancellationTokenSource();

        Task<KeyBindingOutcome> reload = keys.ReloadAsync(source.Token);

        await entered.Task;
        await source.CancelAsync();

        Assert.AreEqual(KeyBindingOutcome.Canceled, await reload.WaitAsync(TimeSpan.FromSeconds(10)), "The caller that canceled has its outcome at once.");

        release.SetResult();

        Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.ApplyAsync("edit.comment", [new KeyChord(KeyTestKit.F5)], KeyBindingConflictPolicy.Reject).WaitAsync(TimeSpan.FromSeconds(10)), "The reload went on and was judged; saves are open.");
        Assert.IsNull(keys.RejectionReason);
        Assert.AreEqual(2, store.Loads, "The reload was not canceled, so it was not repeated either.");
    }

    [TestMethod]
    public async Task AReloadThatEndsWithAnExceptionKeepsTheRefusalThatWasInForce()
    {
        string file = await WriteAsync(("build.run", "F12"));
        var store = new HookedStore(file, (load, _) => load == 3 ? throw new InvalidOperationException("The reload failed.") : Task.CompletedTask);
        WorkbenchKeyBindings keys = await CreateKeysAsync(store);

        await WriteAsync(("build.run", "F12"), ("edit.comment", "F12"));

        Assert.AreEqual(KeyBindingOutcome.InvalidOverrides, await keys.ReloadAsync());
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => keys.ReloadAsync());
        Assert.IsNotNull(keys.RejectionReason, "The exception does not lift the refusal.");
        Assert.AreNotEqual(KeyBindingOutcome.Succeeded, await keys.ApplyAsync("edit.cut", [new KeyChord(KeyTestKit.F5)], KeyBindingConflictPolicy.Reject));

        await WriteAsync(("build.run", "F12"));

        Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.ReloadAsync());
        Assert.IsNull(keys.RejectionReason);
        Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.ApplyAsync("edit.cut", [new KeyChord(KeyTestKit.F5)], KeyBindingConflictPolicy.Reject), "The refusal is lifted, and saves are open.");
    }

    [TestMethod]
    public async Task AReloadThatFailsWithAnExceptionLeavesTheSavesOpen_AsTheStartAfterAFailedCreateDoes()
    {
        string file = await WriteAsync(("build.run", "F12"));
        var store = new FailingStore(file, failingLoad: 2);
        WorkbenchKeyBindings keys = await CreateKeysAsync(store);

        // An exception that the service does not turn into an outcome leaves the wrapper too.
        bool failed = false;

        try
        {
            _ = await keys.ReloadAsync();
        }
        catch (OperationCanceledException)
        {
            failed = true;
        }

        Assert.IsTrue(failed, "The reload fails with the exception.");
        Assert.IsNull(keys.RejectionReason);
        Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.ApplyAsync("edit.comment", [new KeyChord(KeyTestKit.F5)], KeyBindingConflictPolicy.Reject));
    }

    [TestMethod]
    public async Task ASaveThatIsAskedForBetweenTheReadOfARefusedFileAndTheVerdictWaitsAndIsRefused()
    {
        string file = await WriteAsync(("build.run", "F12"));
        var store = new GatedStore(new SharedKeyBindingOverrideStore(file));
        WorkbenchKeyBindings keys = await CreateKeysAsync(store);

        // The file now gives one key to two commands, which the key service refuses.
        await WriteAsync(("build.run", "F12"), ("edit.comment", "F12"));

        string refused = File.ReadAllText(file);
        Task<KeyBindingOutcome> reload = keys.ReloadAsync();

        // The service has read the file and let go of its own gate; the verdict is held back by hand, so the save is asked for exactly in between.
        await store.VerdictReached.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Task<KeyBindingOutcome> save = keys.ApplyAsync("edit.cut", [new KeyChord(KeyTestKit.F5)], KeyBindingConflictPolicy.Reject);

        await Task.Delay(500);

        Assert.IsFalse(save.IsCompleted, "The save waits for the verdict. Without the turn of the wrapper it would run now, on a file that is read and not judged, and write over it.");

        store.ReleaseVerdict.Set();

        Assert.AreEqual(KeyBindingOutcome.InvalidOverrides, await reload.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.AreNotEqual(KeyBindingOutcome.Succeeded, await save.WaitAsync(TimeSpan.FromSeconds(10)), "The save meets the refusal.");
        Assert.AreEqual(refused, File.ReadAllText(file), "The refused file stays as the user wrote it.");
    }

    [TestMethod]
    public async Task TwoReloadsThatAreAskedForDuringARunningReloadGiveExactlyOneExtraReload()
    {
        string file = await WriteAsync(("build.run", "F12"));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new HookedStore(file, async (load, _) =>
        {
            if (load != 2)
                return;

            entered.SetResult();
            await release.Task;
        });
        WorkbenchKeyBindings keys = await CreateKeysAsync(store);

        Assert.AreEqual(1, store.Loads, "The start read the file once.");

        Task<KeyBindingOutcome> running = keys.ReloadAsync();

        await entered.Task;

        Task<KeyBindingOutcome> second = keys.ReloadAsync();
        Task<KeyBindingOutcome> third = keys.ReloadAsync();

        release.SetResult();

        Assert.AreEqual(KeyBindingOutcome.Succeeded, await running.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.AreEqual(KeyBindingOutcome.Succeeded, await second.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.AreEqual(KeyBindingOutcome.Succeeded, await third.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.AreEqual(3, store.Loads, "The start, the reload that ran, and one more for the two that asked meanwhile.");

        Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.ReloadAsync());
        Assert.AreEqual(4, store.Loads, "A reload that is asked for once nothing runs starts at once.");
    }

    [TestMethod]
    public async Task ACallerThatJoinsTheWaitingReloadCancelsOnlyItsOwnWait()
    {
        string file = await WriteAsync(("build.run", "F12"));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new HookedStore(file, async (load, _) =>
        {
            if (load != 2)
                return;

            entered.SetResult();
            await release.Task;
        });
        WorkbenchKeyBindings keys = await CreateKeysAsync(store);
        using var joiner = new CancellationTokenSource();

        Task<KeyBindingOutcome> running = keys.ReloadAsync();

        await entered.Task;

        Task<KeyBindingOutcome> starter = keys.ReloadAsync();
        Task<KeyBindingOutcome> joined = keys.ReloadAsync(joiner.Token);

        await joiner.CancelAsync();

        Assert.AreEqual(KeyBindingOutcome.Canceled, await joined.WaitAsync(TimeSpan.FromSeconds(10)), "The joiner that canceled has its outcome.");

        release.SetResult();

        Assert.AreEqual(KeyBindingOutcome.Succeeded, await running.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.AreEqual(KeyBindingOutcome.Succeeded, await starter.WaitAsync(TimeSpan.FromSeconds(10)), "The reload that the joiner left is still done for the others.");
        Assert.AreEqual(3, store.Loads);
    }

    [TestMethod]
    public async Task ACallerThatStartedTheQueuedReloadAndCancelsItsWaitDoesNotCancelTheJoiners()
    {
        string file = await WriteAsync(("build.run", "F12"));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new HookedStore(file, async (load, _) =>
        {
            if (load != 2)
                return;

            entered.SetResult();
            await release.Task;
        });
        WorkbenchKeyBindings keys = await CreateKeysAsync(store);
        using var starterSource = new CancellationTokenSource();

        Task<KeyBindingOutcome> running = keys.ReloadAsync();

        await entered.Task;

        // The starter of the waiting reload is still waiting for the one that runs when it gives up, and the joiner has not asked for a token.
        Task<KeyBindingOutcome> starter = keys.ReloadAsync(starterSource.Token);
        Task<KeyBindingOutcome> joined = keys.ReloadAsync();

        await starterSource.CancelAsync();

        Assert.AreEqual(KeyBindingOutcome.Canceled, await starter.WaitAsync(TimeSpan.FromSeconds(10)));

        release.SetResult();

        Assert.AreEqual(KeyBindingOutcome.Succeeded, await running.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.AreEqual(KeyBindingOutcome.Succeeded, await joined.WaitAsync(TimeSpan.FromSeconds(10)), "The joiner gets its reload, however the starter ended.");
        Assert.AreEqual(3, store.Loads);
    }

    [TestMethod]
    public async Task AnExceptionOutOfAReloadLeavesTheTurnFree()
    {
        string file = await WriteAsync(("build.run", "F12"));
        var store = new HookedStore(file, (load, _) => load == 2 ? throw new InvalidOperationException("The reload failed.") : Task.CompletedTask);
        WorkbenchKeyBindings keys = await CreateKeysAsync(store);

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => keys.ReloadAsync());

        Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.ApplyAsync("edit.comment", [new KeyChord(KeyTestKit.F5)], KeyBindingConflictPolicy.Reject).WaitAsync(TimeSpan.FromSeconds(10)), "The save does not wait for a turn that nobody gives back.");
        Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.ReloadAsync().WaitAsync(TimeSpan.FromSeconds(10)), "Nor does the next reload.");
    }

    [TestMethod]
    public async Task AStartThatIsTriedAgainWithTheSameStoreIsStillAStart()
    {
        string file = await WriteAsync(("build.run", "F12"));
        var store = new FailingStore(file, failingLoad: 1);

        // The first start is canceled in its read, as when the factory of the key bindings is asked again after a failed create.
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => CreateKeysAsync(store));

        WorkbenchKeyBindings keys = await CreateKeysAsync(store);

        Assert.AreEqual("F12", keys.GetDisplayText("build.run"));
        Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.ApplyAsync("edit.comment", [new KeyChord(KeyTestKit.F5)], KeyBindingConflictPolicy.Reject), "The first save after the second start is not refused.");
    }

    [TestMethod]
    public async Task AFileThatTheStoreOfTheToolkitRefusedStaysRefusedForTheLifeOfTheStore_AReloadChangesNothing()
    {
        string file = await WriteAsync(("build.run", "F12"), ("edit.comment", "F12"));
        WorkbenchKeyBindings keys = await CreateKeysAsync(JsonKeyBindingOverrideStore.Create(file));

        Assert.IsNotNull(keys.RejectionReason);

        await WriteAsync(("build.run", "F12"));

        Assert.AreEqual(KeyBindingOutcome.InvalidOverrides, await keys.ReloadAsync(), "The store reads an empty document from now on, so the reload must not apply it as the keys.");
        Assert.IsNotNull(keys.RejectionReason, "The reason and the outcome agree.");
        Assert.AreEqual("F5", keys.GetDisplayText("build.run"), "The default keys stay.");
    }

    [TestMethod]
    public async Task TwoInstancesThatGiveOneKeyToTwoCommandsDoNotLeaveItOnBoth()
    {
        string file = Path.Combine(_folder, "keys.json");
        var first = new SharedKeyBindingOverrideStore(file);
        var second = new SharedKeyBindingOverrideStore(file);

        await first.LoadAsync();
        await second.LoadAsync();

        Assert.IsTrue(await first.SaveAsync(Overrides(("build.run", "F12"))));
        Assert.IsTrue(await second.SaveAsync(Overrides(("edit.comment", "F12"))), "The process that saves last wins.");

        KeyBindingOverrides saved = await new SharedKeyBindingOverrideStore(file).LoadAsync();

        CollectionAssert.AreEqual(new[] { "edit.comment" }, saved.Entries.Select(static entry => entry.CommandId).ToArray(), "The command that lost its only key follows its defaults again.");

        // The file is one that the key service accepts.
        WorkbenchKeyBindings keys = await CreateKeysAsync(new SharedKeyBindingOverrideStore(file));

        Assert.IsNull(keys.RejectionReason);
        Assert.AreEqual("F12", keys.GetDisplayText("edit.comment"));
        Assert.AreEqual("F5", keys.GetDisplayText("build.run"));
    }

    [TestMethod]
    public void AMergeTakesOnlyTheKeyThatTheSavingProcessGave_AndLeavesTheOtherKeysOfTheCommand()
    {
        KeyBindingOverrides other = Overrides(("build.run", "F12"));

        other.Entries[0].Bindings.Add(Chord("F11"));

        KeyBindingOverrides merged = SharedKeyBindingOverrideStore.Merge(new KeyBindingOverrides(), Overrides(("edit.comment", "F12")), other);

        Assert.AreEqual(2, merged.Entries.Count);
        Assert.AreEqual(1, merged.Entries.Single(static entry => entry.CommandId == "build.run").Bindings.Count, "The other command keeps its second key.");
        Assert.AreEqual("F11", merged.Entries.Single(static entry => entry.CommandId == "build.run").Bindings[0].Strokes[0].KeyName);
    }

    // A store whose read is canceled in the migration of the load with the given number, by an exception that no token asked for.
    private sealed class FailingStore(string file, int failingLoad) : SharedKeyBindingOverrideStore(file)
    {
        private int _loads;

        protected override Task OnLoadedAsync(JsonKeyBindingOverrideStore store, KeyBindingOverrides loaded, CancellationToken cancellationToken)
            => ++_loads == failingLoad ? throw new OperationCanceledException() : Task.CompletedTask;
    }

    // A store that runs a hook in the migration of each load, with the number of the load.
    private sealed class HookedStore(string file, Func<int, CancellationToken, Task> hook) : SharedKeyBindingOverrideStore(file)
    {
        private int _loads;

        public int Loads => Volatile.Read(ref _loads);

        protected override Task OnLoadedAsync(JsonKeyBindingOverrideStore store, KeyBindingOverrides loaded, CancellationToken cancellationToken)
            => hook(Interlocked.Increment(ref _loads), cancellationToken);
    }

    // A store that tells when the key service gives its verdict on a refused file and holds the verdict back until the test lets it go, so a save can be asked for exactly in between.
    private sealed class GatedStore(SharedKeyBindingOverrideStore inner) : IKeyBindingOverrideStore, IKeyBindingStoreRejection
    {
        public TaskCompletionSource VerdictReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ManualResetEventSlim ReleaseVerdict { get; } = new();

        public string? RejectionReason => inner.RejectionReason;

        public Task<KeyBindingOverrides> LoadAsync(CancellationToken cancellationToken = default)
            => inner.LoadAsync(cancellationToken);

        public Task<bool> SaveAsync(KeyBindingOverrides snapshot, CancellationToken cancellationToken = default)
            => inner.SaveAsync(snapshot, cancellationToken);

        public void Reject(string reason)
        {
            VerdictReached.TrySetResult();
            ReleaseVerdict.Wait(TimeSpan.FromSeconds(30));
            inner.Reject(reason);
        }

        public void LiftRejection()
            => inner.LiftRejection();
    }

    private async Task<string> WriteAsync(params (string Command, string Key)[] entries)
    {
        string file = Path.Combine(_folder, "keys.json");

        await JsonKeyBindingOverrideStore.Create(file).SaveAsync(Overrides(entries), CancellationToken.None);

        return file;
    }

    private static async Task<WorkbenchKeyBindings> CreateKeysAsync(IKeyBindingOverrideStore store)
        => await new KeyTestKit().CreateAsync(store);

    private static KeyBindingOverrides Overrides(params (string Command, string Key)[] entries)
    {
        var overrides = new KeyBindingOverrides();

        foreach ((string command, string key) in entries)
        {
            var entry = new KeyBindingOverrideEntry { CommandId = command };

            entry.Bindings.Add(Chord(key));
            overrides.Entries.Add(entry);
        }

        return overrides;
    }

    private static KeyBindingOverrideChord Chord(string key)
    {
        var chord = new KeyBindingOverrideChord();

        chord.Strokes.Add(new KeyBindingOverrideStroke { KeyName = key, Modifiers = string.Empty });

        return chord;
    }
}
