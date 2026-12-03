using System.IO;
using System.Text.Json;
using TombLib.Workbench.Settings;

namespace TombLib.Workbench.Tests.Settings;

[TestClass]
public class WorkbenchSettingsStoreTests
{
    private string _folder = string.Empty;

    private string FilePath
        => Path.Combine(_folder, "settings.json");

    [TestInitialize]
    public void SetUp()
        => _folder = Path.Combine(Path.GetTempPath(), "TombLibWorkbenchJsonStore", Path.GetRandomFileName());

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public async Task ConcurrentWritesOfDifferentKeys_AllLand()
    {
        var store = new WorkbenchSettingsStore(FilePath);

        await store.LoadAsync();

        const int count = 24;

        SettingsWriteResult[] results = await Task.WhenAll(Enumerable.Range(0, count)
            .Select(index => Task.Run(() => store.SetValueAsync("key." + index, Number(index)))));

        Assert.IsTrue(results.All(static result => result.Succeeded), string.Join("; ", results.Select(static result => result.Outcome + " " + result.Reason)));
        Assert.AreEqual(count, store.Values.Count, "Every value is in the store.");

        using JsonDocument file = JsonDocument.Parse(File.ReadAllText(FilePath));

        for (var index = 0; index < count; index++)
            Assert.AreEqual(index, file.RootElement.GetProperty("key." + index).GetInt32(), "key." + index + " is in the file.");
    }

    [TestMethod]
    public async Task ConcurrentBatchesAndRemovals_KeepEveryOtherKey()
    {
        var store = new WorkbenchSettingsStore(FilePath);

        await store.LoadAsync();
        Assert.IsTrue((await store.SetValuesAsync([Pair("a", 1), Pair("b", 2), Pair("c", 3)])).Succeeded);

        SettingsWriteResult[] results = await Task.WhenAll(
            Task.Run(() => store.SetValuesAsync([Pair("d", 4), Pair("e", 5)])),
            Task.Run(() => store.SetValuesAsync([new KeyValuePair<string, JsonElement?>("b", null)])),
            Task.Run(() => store.SetValueAsync("f", Number(6))));

        Assert.IsTrue(results.All(static result => result.Succeeded));
        CollectionAssert.AreEquivalent(new[] { "a", "c", "d", "e", "f" }, store.Values.Keys.ToList());
    }

    [TestMethod]
    public async Task AFileThatAnotherProgramChanged_IsReloadedAndTheValueIsWrittenOnTop()
    {
        var store = new WorkbenchSettingsStore(FilePath);

        await store.LoadAsync();
        Assert.IsTrue((await store.SetValueAsync("mine", Number(1))).Succeeded);

        // Another program edits the file after the store wrote it.
        File.WriteAllText(FilePath, """{ "mine": 1, "theirs": 7, "version": 1 }""");

        SettingsWriteResult result = await store.SetValueAsync("later", Number(2));

        Assert.IsTrue(result.Succeeded, result.Outcome + " " + result.Reason);
        Assert.AreEqual(7, store.Values["theirs"].GetInt32(), "The change of the other program is kept.");
        Assert.AreEqual(2, store.Values["later"].GetInt32());

        using JsonDocument file = JsonDocument.Parse(File.ReadAllText(FilePath));

        Assert.AreEqual(7, file.RootElement.GetProperty("theirs").GetInt32());
        Assert.AreEqual(2, file.RootElement.GetProperty("later").GetInt32());
    }

    [TestMethod]
    public async Task ABrokenFile_RejectsTheWrite_AndLeavesTheFileAlone()
    {
        const string broken = """{ "a": 1, """;

        _ = Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, broken);

        var store = new WorkbenchSettingsStore(FilePath);

        await store.LoadAsync();

        SettingsWriteResult result = await store.SetValueAsync("b", Number(2));

        Assert.AreEqual(SettingsWriteOutcome.Rejected, result.Outcome);
        Assert.AreEqual(broken, File.ReadAllText(FilePath));
    }

    [TestMethod]
    public async Task ABlankId_Throws_AndWritesNothing()
    {
        var store = new WorkbenchSettingsStore(FilePath);

        await store.LoadAsync();

        _ = await Assert.ThrowsExceptionAsync<ArgumentException>(() => store.SetValuesAsync([Pair("a", 1), new KeyValuePair<string, JsonElement?>(" ", Number(2))]));

        Assert.IsFalse(File.Exists(FilePath));
    }

    private static JsonElement Number(int value)
        => JsonSerializer.SerializeToElement(value);

    private static KeyValuePair<string, JsonElement?> Pair(string id, int value)
        => new(id, Number(value));
}
