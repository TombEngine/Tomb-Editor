using System.Text.Json;
using TombLib.Workbench.Settings;

namespace TombLib.Workbench.Tests.Settings;

[TestClass]
public class CachedSettingsTests
{
    private static readonly SettingDescriptor<int> s_depth = new("editor.depth", "General", 20, Text("Depth"), Text("The depth."));
    private static readonly SettingDescriptor<int> s_width = new("editor.width", "General", 10, Text("Width"), Text("The width."));

    [TestMethod]
    public void ARead_IsRemembered_UntilASettingChanges()
    {
        var store = new CountingStore();
        using var inner = new SettingsService(Registry(), store);
        using var settings = new CachedSettings(inner);
        Assert.AreEqual(20, settings.Get(s_depth));
        int reads = store.Reads;

        for (int i = 0; i < 100; i++)
            Assert.AreEqual(20, settings.Get(s_depth));

        Assert.AreEqual(reads, store.Reads, "The value is not read from the store again.");

        _ = settings.SetAsync(s_depth, 7).Result;

        Assert.AreEqual(7, settings.Get(s_depth), "A change forgets the value.");
    }

    [TestMethod]
    public void AHandlerOfAChange_ReadsTheNewValueOfEverySettingOfTheBatch()
    {
        using var inner = new SettingsService(Registry(), new MemorySettingsStore());
        using var settings = new CachedSettings(inner);
        Assert.AreEqual(20, settings.Get(s_depth));
        Assert.AreEqual(10, settings.Get(s_width));
        var seen = new List<string>();

        settings.SettingChanged += (_, e) => seen.Add($"{e.Id}={settings.Get(s_depth)},{settings.Get(s_width)}");
        using IDisposable subscription = settings.Subscribe(s_width, value => seen.Add($"width={value},{settings.Get(s_depth)}"));

        _ = settings.SetValuesAsync([new SettingValue(s_depth, 1), new SettingValue(s_width, 2)]).Result;

        CollectionAssert.AreEqual(new[] { "editor.depth=1,2", "editor.width=1,2", "width=2,1" }, seen);
    }

    private static SettingsRegistry Registry()
    {
        var registry = new SettingsRegistry();
        registry.Register([s_depth, s_width]);

        return registry;
    }

    private static LocalizedText Text(string english)
        => new("~Test." + english, english);

    // A memory store that counts the reads of a value.
    private sealed class CountingStore : ISettingsStore
    {
        private readonly MemorySettingsStore _inner = new();
        private readonly CountingValues _values;

        public CountingStore()
            => _values = new CountingValues(this);

        public int Reads { get; private set; }

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        public string FilePath => string.Empty;

        public IReadOnlyDictionary<string, JsonElement> Values => _values;

        public string? RejectionReason => null;

        public Task LoadAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task ReloadAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<SettingsWriteResult> SetValueAsync(string id, JsonElement? value, CancellationToken cancellationToken = default)
            => _inner.SetValueAsync(id, value, cancellationToken);

        public Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default)
            => _inner.SetValuesAsync(values, cancellationToken);

        private sealed class CountingValues(CountingStore owner) : IReadOnlyDictionary<string, JsonElement>
        {
            public JsonElement this[string key] => owner._inner.Values[key];

            public IEnumerable<string> Keys => owner._inner.Values.Keys;

            public IEnumerable<JsonElement> Values => owner._inner.Values.Values;

            public int Count => owner._inner.Values.Count;

            public bool ContainsKey(string key)
                => owner._inner.Values.ContainsKey(key);

            public bool TryGetValue(string key, out JsonElement value)
            {
                owner.Reads++;

                return owner._inner.Values.TryGetValue(key, out value);
            }

            public IEnumerator<KeyValuePair<string, JsonElement>> GetEnumerator()
                => owner._inner.Values.GetEnumerator();

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
                => GetEnumerator();
        }
    }
}
