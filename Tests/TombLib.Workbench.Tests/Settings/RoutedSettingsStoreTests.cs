using System.IO;
using System.Text.Json;
using TombLib.Workbench.Settings;

namespace TombLib.Workbench.Tests.Settings;

[TestClass]
public class RoutedSettingsStoreTests
{
    private string _folder = string.Empty;

    private string MainFile
        => Path.Combine(_folder, "settings.json");

    private string StateFile
        => Path.Combine(_folder, "state.json");

    [TestInitialize]
    public void SetUp()
        => _folder = Path.Combine(Path.GetTempPath(), "TombLibWorkbenchRoutedStore", Path.GetRandomFileName());

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public async Task EachIdIsWrittenToTheFileOfItsRoute()
    {
        RoutedSettingsStore store = await CreateLoadedAsync();

        SettingsWriteResult result = await store.SetValuesAsync([Pair("editor.undo", 5), Pair("state.width", 640)]);

        Assert.IsTrue(result.Succeeded, result.Outcome + " " + result.Reason);
        Assert.IsTrue(ReadFile(MainFile).ContainsKey("editor.undo"));
        Assert.IsFalse(ReadFile(MainFile).ContainsKey("state.width"), "The state is not in the main file.");
        Assert.IsTrue(ReadFile(StateFile).ContainsKey("state.width"));
        Assert.AreEqual(5, store.Values["editor.undo"].GetInt32());
        Assert.AreEqual(640, store.Values["state.width"].GetInt32());
        CollectionAssert.AreEquivalent(new[] { "editor.undo", "state.width" }, store.Values.Keys.ToList());
    }

    [TestMethod]
    public async Task AnIdInTheWrongFile_IsNotSeen()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(MainFile, """{ "state.width": 1, "editor.undo": 2 }""");

        RoutedSettingsStore store = await CreateLoadedAsync();

        Assert.IsFalse(store.Values.ContainsKey("state.width"), "A state id is read from the state file only.");
        Assert.AreEqual(1, store.Values.Count);
    }

    [TestMethod]
    public async Task ABrokenFile_RefusesTheWholeBatch()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(StateFile, "{ not json");

        RoutedSettingsStore store = await CreateLoadedAsync();
        SettingsWriteResult result = await store.SetValuesAsync([Pair("editor.undo", 5), Pair("state.width", 640)]);

        Assert.IsFalse(result.Succeeded);
        Assert.IsNotNull(store.RejectionReason);
        Assert.IsFalse(File.Exists(MainFile), "Nothing of the batch is written.");
        Assert.IsTrue((await store.SetValueAsync("editor.undo", Number(5))).Succeeded, "A write that reaches only the good file goes on.");
    }

    [TestMethod]
    public async Task AChangeOfEitherFile_RaisesChanged()
    {
        RoutedSettingsStore store = await CreateLoadedAsync();
        int changes = 0;
        store.Changed += (_, _) => changes++;

        Directory.CreateDirectory(_folder);
        File.WriteAllText(StateFile, """{ "state.width": 3 }""");
        await store.ReloadAsync();

        Assert.IsTrue(changes > 0);
        Assert.AreEqual(3, store.Values["state.width"].GetInt32());
    }

    private async Task<RoutedSettingsStore> CreateLoadedAsync()
    {
        var store = new RoutedSettingsStore(new WorkbenchSettingsStore(MainFile), [SettingsStoreRoute.ForPrefix("state.", new WorkbenchSettingsStore(StateFile))]);

        await store.LoadAsync();

        return store;
    }

    private static Dictionary<string, JsonElement> ReadFile(string path)
        => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(path)) ?? [];

    private static JsonElement Number(int value)
        => JsonSerializer.SerializeToElement(value);

    private static KeyValuePair<string, JsonElement?> Pair(string id, int value)
        => new(id, Number(value));
}
