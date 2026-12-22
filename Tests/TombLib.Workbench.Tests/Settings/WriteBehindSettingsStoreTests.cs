using System.IO;
using System.Text.Json;
using TombLib.Workbench.Settings;

namespace TombLib.Workbench.Tests.Settings;

[TestClass]
public class WriteBehindSettingsStoreTests
{
    private static readonly SettingDescriptor<int> s_depth = new("editor.depth", "General", 20, new LocalizedText("depth", "Depth"), new LocalizedText("depth.description", "Depth."));

    private string _folder = string.Empty;

    private string File
        => Path.Combine(_folder, "settings.json");

    [TestInitialize]
    public void SetUp()
        => _folder = Path.Combine(Path.GetTempPath(), "TombLibWorkbenchWriteBehind", Path.GetRandomFileName());

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public async Task AWrite_IsInForceBeforeItReturns_AndTheChangeIsRaisedOnTheCallingThread()
    {
        var inner = new GatedStore(new WorkbenchSettingsStore(File));
        var store = new WriteBehindSettingsStore(inner);
        await store.LoadAsync();
        using var settings = new SettingsService(Registry(), store);
        var seen = new List<(int Value, int Thread)>();
        settings.SettingChanged += (_, _) => seen.Add((settings.Get(s_depth), Environment.CurrentManagedThreadId));

        // The inner store holds every write until it is let go, as a slow disk does.
        Task<SettingsWriteResult> write = settings.SetAsync(s_depth, 7);

        Assert.IsTrue(write.IsCompleted, "The write returns before the file is written.");
        Assert.IsTrue((await write).Succeeded);
        Assert.AreEqual(7, settings.Get(s_depth));
        CollectionAssert.AreEqual(new[] { (7, Environment.CurrentManagedThreadId) }, seen, "One notice, raised inside the write, with the new value.");
        Assert.IsFalse(System.IO.File.Exists(File), "The file is not written yet.");

        inner.Release();
        Assert.IsTrue((await store.FlushAsync()).Succeeded);
        Assert.AreEqual(7, ReadFile()["editor.depth"].GetInt32());
    }

    [TestMethod]
    public async Task WritesThatComeInWhileTheFileIsWritten_GoWithTheNextWrite_AndTheLastValueWins()
    {
        var inner = new GatedStore(new WorkbenchSettingsStore(File));
        var store = new WriteBehindSettingsStore(inner);
        await store.LoadAsync();

        await store.SetValueAsync("editor.depth", Number(1));
        await inner.Started;

        // The first write is running; these wait for it, and only the last of them is written.
        for (int value = 2; value <= 50; value++)
            await store.SetValueAsync("editor.depth", Number(value));

        Assert.AreEqual(50, store.Values["editor.depth"].GetInt32(), "A reader sees the last value at once.");

        inner.Release();
        Assert.IsTrue((await store.FlushAsync()).Succeeded);

        Assert.AreEqual(50, ReadFile()["editor.depth"].GetInt32());
        Assert.AreEqual(50, store.Values["editor.depth"].GetInt32());
        Assert.IsTrue(inner.Writes <= 3, "The values that waited together went in one write, not in " + inner.Writes + ".");
    }

    [TestMethod]
    public async Task ARemoval_HidesTheValueAtOnce_AndRemovesItFromTheFile()
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File, """{ "editor.depth": 9, "other": 1 }""");
        var store = new WriteBehindSettingsStore(new WorkbenchSettingsStore(File));
        await store.LoadAsync();

        await store.SetValueAsync("editor.depth", null);

        Assert.IsFalse(store.Values.ContainsKey("editor.depth"));
        CollectionAssert.AreEquivalent(new[] { "other" }, store.Values.Keys.ToList());

        Assert.IsTrue((await store.FlushAsync()).Succeeded);
        Assert.IsFalse(ReadFile().ContainsKey("editor.depth"));
    }

    [TestMethod]
    public async Task ARemovalWhoseWriteEndsWhileTheValuesAreRead_DoesNotShowTheOldValueAgain()
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File, """{ "editor.depth": 9, "other": 1 }""");
        var inner = new SlowReadStore(new WorkbenchSettingsStore(File));
        var store = new WriteBehindSettingsStore(inner);
        await store.LoadAsync();

        await store.SetValueAsync("editor.depth", null);

        // The write of the removal ends after the values of the file were taken and before the reader has them.
        inner.WhileRead = () => Assert.IsTrue(store.FlushAsync().Wait(TimeSpan.FromSeconds(20)));

        CollectionAssert.AreEquivalent(new[] { "other" }, store.Values.Keys.ToList());
    }

    [TestMethod]
    public async Task AWriteThatFails_KeepsTheValueInForce_AndTheNextFlushWritesIt()
    {
        var inner = new FailingStore(new WorkbenchSettingsStore(File));
        var store = new WriteBehindSettingsStore(inner);
        await store.LoadAsync();

        await store.SetValueAsync("editor.depth", Number(4));
        SettingsWriteResult failed = await store.FlushAsync();

        Assert.IsFalse(failed.Succeeded, "The flush says that the file is not written.");
        Assert.AreEqual(4, store.Values["editor.depth"].GetInt32(), "The value stays in force.");

        inner.Fails = false;
        Assert.IsTrue((await store.FlushAsync()).Succeeded);
        Assert.AreEqual(4, ReadFile()["editor.depth"].GetInt32());
    }

    [TestMethod]
    public async Task AReloadOfTheFile_DoesNotTakeBackAValueThatWaits()
    {
        var inner = new GatedStore(new WorkbenchSettingsStore(File));
        var store = new WriteBehindSettingsStore(inner);
        await store.LoadAsync();
        await store.SetValueAsync("editor.depth", Number(3));
        await inner.Started;

        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File, """{ "editor.depth": 8, "other": 2 }""");
        await store.ReloadAsync();

        Assert.AreEqual(3, store.Values["editor.depth"].GetInt32(), "The value that waits wins over the reloaded file.");
        Assert.AreEqual(2, store.Values["other"].GetInt32(), "The rest of the reloaded file is read.");

        inner.Release();
        Assert.IsTrue((await store.FlushAsync()).Succeeded);
        Assert.AreEqual(3, store.Values["editor.depth"].GetInt32());
    }

    private static SettingsRegistry Registry()
    {
        var registry = new SettingsRegistry();
        registry.Register([s_depth]);

        return registry;
    }

    private Dictionary<string, JsonElement> ReadFile()
        => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(System.IO.File.ReadAllText(File)) ?? [];

    private static JsonElement Number(int value)
        => JsonSerializer.SerializeToElement(value);

    // A store whose writes wait until the test lets them go.
    private sealed class GatedStore(ISettingsStore inner) : DelegatingStore(inner)
    {
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Writes { get; private set; }

        public Task Started => _started.Task;

        public void Release()
            => _released.TrySetResult();

        public override async Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default)
        {
            Writes++;
            _started.TrySetResult();
            await _released.Task;

            return await base.SetValuesAsync(values, cancellationToken);
        }
    }

    // A store that lets a step run once between taking its values and handing them out. Its writes wait for that step.
    private sealed class SlowReadStore(ISettingsStore inner) : DelegatingStore(inner)
    {
        private readonly TaskCompletionSource _isRead = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Action? WhileRead { get; set; }

        public override IReadOnlyDictionary<string, JsonElement> Values
        {
            get
            {
                IReadOnlyDictionary<string, JsonElement> values = base.Values;
                Action? step = WhileRead;

                WhileRead = null;

                if (step is not null)
                {
                    _isRead.TrySetResult();
                    step();
                }

                return values;
            }
        }

        public override async Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default)
        {
            await _isRead.Task;

            return await base.SetValuesAsync(values, cancellationToken);
        }
    }

    // A store whose writes fail while Fails is set, as a full disk does.
    private sealed class FailingStore(ISettingsStore inner) : DelegatingStore(inner)
    {
        public bool Fails { get; set; } = true;

        public override Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default)
            => Fails ? Task.FromResult(new SettingsWriteResult(SettingsWriteOutcome.Failed, "The disk is full.")) : base.SetValuesAsync(values, cancellationToken);
    }

    private abstract class DelegatingStore(ISettingsStore inner) : ISettingsStore
    {
        public event EventHandler? Changed
        {
            add => inner.Changed += value;
            remove => inner.Changed -= value;
        }

        public string FilePath => inner.FilePath;

        public virtual IReadOnlyDictionary<string, JsonElement> Values => inner.Values;

        public string? RejectionReason => inner.RejectionReason;

        public Task LoadAsync(CancellationToken cancellationToken = default)
            => inner.LoadAsync(cancellationToken);

        public Task ReloadAsync(CancellationToken cancellationToken = default)
            => inner.ReloadAsync(cancellationToken);

        public Task<SettingsWriteResult> SetValueAsync(string id, JsonElement? value, CancellationToken cancellationToken = default)
            => SetValuesAsync([new(id, value)], cancellationToken);

        public virtual Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default)
            => inner.SetValuesAsync(values, cancellationToken);
    }
}
