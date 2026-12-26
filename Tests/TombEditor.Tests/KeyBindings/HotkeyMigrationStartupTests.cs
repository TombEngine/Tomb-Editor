using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.KeyBindings;
using NLog;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Tests.Characterization;
using TombLib.Input;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The start of the program that writes the keys of the XML configuration to the file of the key bindings: only when that file is missing, never a change of the XML, and a file
/// that the key bindings service reads as the keys of the user.
/// </summary>
[TestClass]
[DoNotParallelize]
public class HotkeyMigrationStartupTests
{
    private static readonly Dictionary<EditorKey, string> s_names = Hotkey.FriendlyKeyNameTable
        .Where(static pair => !pair.Key.ToString().StartsWith("Oem", StringComparison.Ordinal))
        .ToDictionary(static pair => pair.Key, static pair => pair.Value);

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "te-migration-" + Guid.NewGuid().ToString("N"))).FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void TheCustomizedKeysAreWrittenOnceAndTheKeyBindingsServiceReadsThemAsTheKeysOfTheUser()
    {
        string xml = CopyFixture("customized");
        string json = Path.Combine(_folder, "TombEditorKeyBindings.json");
        var log = new List<LogEventInfo>();

        Assert.IsTrue(HotkeyMigrationStartup.RunWhenMissing(xml, json, KeyboardLayout.Qwerty, s_names, log));
        Assert.IsTrue(File.Exists(json));
        Assert.AreEqual(2, log.Count(static line => line.Level == LogLevel.Warn), "The two keys that went to the user's commands are logged.");
        Assert.AreEqual(1, log.Count(static line => line.Level == LogLevel.Info));

        StaUiThread.Run(() =>
        {
            var ran = new List<string>();
            (ServiceProvider provider, WorkbenchKeyBindings keys) = CreateKeys(json, ran);

            using (provider)
            {
                Assert.AreEqual("Ctrl+Shift+U", keys.GetDisplayText("Undo"));
                Assert.AreEqual(string.Empty, keys.GetDisplayText("Redo"), "The user removed the keys of Redo.");
                Assert.AreEqual("F9", keys.GetDisplayText("SwitchLightingMode"));
                Assert.AreEqual("Ctrl+Alt+I", keys.GetDisplayText("AddItem"));
                Assert.AreEqual(string.Empty, keys.GetDisplayText("AverageFloor"), "AddItem took the default key of AverageFloor.");
                Assert.AreEqual(string.Empty, keys.GetDisplayText("NewRoomUp"), "Undo took the default key of NewRoomUp.");
                StringAssert.Contains(keys.GetDisplayText("SaveLevel"), "F12");
                Assert.AreEqual("Delete", keys.GetDisplayText("Delete"), "A command that the user did not change has its default key.");

                Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(new KeyStroke(KeyCode.U, KeyModifiers.Control | KeyModifiers.Shift)));
                Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(new KeyStroke(KeyCode.Z, KeyModifiers.Control)), "The old default key of Undo is free.");
                CollectionAssert.AreEqual(new[] { "Undo" }, ran);
            }
        });
    }

    [TestMethod]
    public void TheUserHearsOnceWhichKeysTheMigrationChanged()
    {
        string xml = Path.Combine(_folder, "TombEditorConfiguration.xml");
        string json = Path.Combine(_folder, "TombEditorKeyBindings.json");

        File.WriteAllText(xml, """
            <Configuration><UI_Hotkeys>
              <HotkeySet CommandName="AddItem" Hotkeys="F9" />
              <HotkeySet CommandName="SaveLevel" Hotkeys="F9" />
              <HotkeySet CommandName="SwitchBlendMode" Hotkeys="CapsLock" />
            </UI_Hotkeys></Configuration>
            """);

        var lostKeys = new List<LostHotkey>();

        Assert.IsTrue(HotkeyMigrationStartup.RunWhenMissing(xml, json, KeyboardLayout.Qwerty, s_names, [], lostKeys));

        LostHotkey shared = lostKeys.Single(static lost => lost.Command.Name is "AddItem" or "SaveLevel");

        Assert.AreEqual(shared.Command.Name == "AddItem" ? "SaveLevel" : "AddItem", shared.Owner?.Name);
        Assert.IsNull(lostKeys.Single(static lost => lost.Command.Name == "SwitchBlendMode").Owner, "No command has the key.");

        using var scope = new DialogServiceScope();

        HotkeyMigrationStartup.ShowLostKeys(lostKeys, scope.Messages);

        string message = (string)Moq.Mock.Get(scope.Messages).Invocations.Single().Arguments[0];

        StringAssert.Contains(message, shared.Key);
        StringAssert.Contains(message, shared.Command.FriendlyName);
        Assert.IsFalse(message.Contains('{'), message);

        lostKeys.Clear();

        Assert.IsFalse(HotkeyMigrationStartup.RunWhenMissing(xml, json, KeyboardLayout.Qwerty, s_names, [], lostKeys));

        HotkeyMigrationStartup.ShowLostKeys(lostKeys, scope.Messages);

        Assert.AreEqual(1, scope.Calls, "The next start says nothing.");
    }

    [TestMethod]
    [DataRow(null, 1, DisplayName = "The old version had no palette")]
    [DataRow("UseDefault", 1, DisplayName = "It had the search of the menus, which had no key")]
    [DataRow("Ctrl+Shift+P", 2, DisplayName = "The user gave that search the key")]
    public void AKeyThatTheOldVersionDidNotHaveIsNotReported(string? keysOfTheMenuSearch, int expected)
    {
        // The old version wrote every command it had into the file, also those with their default keys.
        string xml = Path.Combine(_folder, "TombEditorConfiguration.xml");

        File.WriteAllText(xml, $"""
            <Configuration><UI_Hotkeys>
              <HotkeySet CommandName="AddItem" Hotkeys="Ctrl+Shift+P, Ctrl+O" />
              <HotkeySet CommandName="OpenLevel" Hotkeys="UseDefault" />
              {(keysOfTheMenuSearch is null ? string.Empty : $"<HotkeySet CommandName='SearchMenus' Hotkeys='{keysOfTheMenuSearch}' />")}
            </UI_Hotkeys></Configuration>
            """);

        var lostKeys = new List<LostHotkey>();
        var log = new List<LogEventInfo>();

        Assert.IsTrue(HotkeyMigrationStartup.RunWhenMissing(xml, Path.Combine(_folder, "TombEditorKeyBindings.json"), KeyboardLayout.Qwerty, s_names, log, lostKeys));

        Assert.AreEqual(expected, lostKeys.Count);
        Assert.IsTrue(lostKeys.Any(static lost => lost.Command.Name == "OpenLevel"));
        Assert.AreEqual(2, log.Count(static line => line.Level == LogLevel.Warn), "The log names every key.");
    }

    [TestMethod]
    public void TheXmlIsNeverChanged_AndASecondRunWritesNothing()
    {
        string xml = CopyFixture("customized");
        string json = Path.Combine(_folder, "TombEditorKeyBindings.json");
        byte[] xmlBefore = File.ReadAllBytes(xml);

        Assert.IsTrue(HotkeyMigrationStartup.RunWhenMissing(xml, json, KeyboardLayout.Qwerty, s_names, []));

        byte[] jsonAfterFirst = File.ReadAllBytes(json);
        DateTime written = File.GetLastWriteTimeUtc(json);

        Assert.IsFalse(HotkeyMigrationStartup.RunWhenMissing(xml, json, KeyboardLayout.Qwerty, s_names, []), "The file of the key bindings exists, so nothing runs.");
        CollectionAssert.AreEqual(jsonAfterFirst, File.ReadAllBytes(json));
        Assert.AreEqual(written, File.GetLastWriteTimeUtc(json));
        CollectionAssert.AreEqual(SHA256.HashData(xmlBefore), SHA256.HashData(File.ReadAllBytes(xml)), "The element UI_Hotkeys stays in the XML as it was.");
    }

    [TestMethod]
    public void AnExistingFileOfTheKeyBindingsIsNeverReplaced()
    {
        string xml = CopyFixture("customized");
        string json = Path.Combine(_folder, "TombEditorKeyBindings.json");

        File.WriteAllText(json, "{ \"version\": 1 }");

        Assert.IsFalse(HotkeyMigrationStartup.RunWhenMissing(xml, json, KeyboardLayout.Qwerty, s_names, []));
        Assert.AreEqual("{ \"version\": 1 }", File.ReadAllText(json));
    }

    [TestMethod]
    public void NothingCustomizedWritesNoFile()
    {
        string xml = CopyFixture("default");
        string json = Path.Combine(_folder, "TombEditorKeyBindings.json");

        Assert.IsFalse(HotkeyMigrationStartup.RunWhenMissing(xml, json, KeyboardLayout.Qwerty, s_names, []));
        Assert.IsFalse(File.Exists(json));
    }

    [TestMethod]
    public void NoConfigurationFileAndABrokenOneWriteNothingAndDoNotThrow()
    {
        string json = Path.Combine(_folder, "TombEditorKeyBindings.json");
        var log = new List<LogEventInfo>();

        Assert.IsFalse(HotkeyMigrationStartup.RunWhenMissing(Path.Combine(_folder, "missing.xml"), json, KeyboardLayout.Qwerty, s_names, log));

        string broken = Path.Combine(_folder, "broken.xml");

        File.WriteAllText(broken, "<Configuration><UI_Hotkeys>");

        Assert.IsFalse(HotkeyMigrationStartup.RunWhenMissing(broken, json, KeyboardLayout.Qwerty, s_names, log));
        Assert.IsFalse(File.Exists(json));
        Assert.AreEqual(1, log.Count(static line => line.Level == LogLevel.Warn && line.Exception is not null));
    }

    [TestMethod]
    public void TheMigrationTakesTheTurnOnTheFileAndFindsTheFileThatAnotherInstanceWroteMeanwhile()
    {
        // Two instances start at the same moment: the one that has the turn writes the file; the other waits for it and then finds the file there, and writes nothing.
        string xml = CopyFixture("customized");
        string json = Path.Combine(_folder, "TombEditorKeyBindings.json");
        var log = new List<LogEventInfo>();

        using IDisposable turn = ProcessFileTurn.AcquireAsync(json).GetAwaiter().GetResult();
        Task<bool> migration = Task.Run(() => HotkeyMigrationStartup.RunWhenMissing(xml, json, KeyboardLayout.Qwerty, s_names, log));

        Thread.Sleep(200);

        Assert.IsFalse(migration.IsCompleted, "The migration waits for the turn.");

        File.WriteAllText(json, "{ \"written\": \"by the other instance\" }");
        turn.Dispose();

        Assert.IsFalse(migration.GetAwaiter().GetResult(), "The file is there now, so nothing is migrated.");
        Assert.AreEqual("{ \"written\": \"by the other instance\" }", File.ReadAllText(json));
        Assert.AreEqual(0, log.Count);
    }

    [TestMethod]
    public void AFileWithoutTheElementWritesNothing()
    {
        string xml = Path.Combine(_folder, "TombEditorConfiguration.xml");

        File.WriteAllText(xml, "<Configuration><Editor_AllowMultipleInstances>true</Editor_AllowMultipleInstances></Configuration>");

        Assert.IsFalse(HotkeyMigrationStartup.RunWhenMissing(xml, Path.Combine(_folder, "TombEditorKeyBindings.json"), KeyboardLayout.Qwerty, s_names, []));
    }

    [TestMethod]
    public void AFailedSaveIsAWarningAndNotASuccess_AndTheNextStartTriesAgain()
    {
        // A directory where the file of the key bindings should be: nothing can be written there. The store answers false or throws; either way the start goes on, the log has a
        // warning and no line says that the keys were migrated.
        string xml = CopyFixture("customized");
        string json = Path.Combine(_folder, "TombEditorKeyBindings.json");
        var log = new List<LogEventInfo>();

        Directory.CreateDirectory(json);

        Assert.IsFalse(HotkeyMigrationStartup.RunWhenMissing(xml, json, KeyboardLayout.Qwerty, s_names, log));
        Assert.IsFalse(log.Any(static line => line.Level == LogLevel.Info), "No line says that the keys were migrated.");
        Assert.IsTrue(log.Any(static line => line.Level == LogLevel.Warn && line.FormattedMessage.Contains("could not", StringComparison.Ordinal)));

        Directory.Delete(json);

        Assert.IsTrue(HotkeyMigrationStartup.RunWhenMissing(xml, json, KeyboardLayout.Qwerty, s_names, []), "Once the file can be written, the next start migrates.");
    }

    [TestMethod]
    public void AnUnexpectedFailureIsLoggedAndTheStartGoesOn()
    {
        // The boundary of the start catches whatever goes wrong, not only the failures of the files.
        string xml = CopyFixture("customized");
        var log = new List<LogEventInfo>();

        Assert.IsFalse(HotkeyMigrationStartup.RunWhenMissing(xml, Path.Combine(_folder, "TombEditorKeyBindings.json"), KeyboardLayout.Qwerty, new ThrowingNames(), log));
        Assert.AreEqual(1, log.Count(static line => line.Level == LogLevel.Warn && line.Exception is InvalidOperationException));
    }
    private sealed class ThrowingNames : IReadOnlyDictionary<EditorKey, string>
    {
        public string this[EditorKey key] => throw new InvalidOperationException("names");

        public IEnumerable<EditorKey> Keys => throw new InvalidOperationException("names");

        public IEnumerable<string> Values => throw new InvalidOperationException("names");

        public int Count => throw new InvalidOperationException("names");

        public bool ContainsKey(EditorKey key) => throw new InvalidOperationException("names");

        public bool TryGetValue(EditorKey key, out string value) => throw new InvalidOperationException("names");

        public IEnumerator<KeyValuePair<EditorKey, string>> GetEnumerator() => throw new InvalidOperationException("names");

        IEnumerator IEnumerable.GetEnumerator() => throw new InvalidOperationException("names");
    }

    private string CopyFixture(string sample)
    {
        string path = Path.Combine(_folder, "TombEditorConfiguration.xml");

        File.Copy(Path.Combine(CharacterizationPaths.HotkeyFixtures, sample + ".xml"), path);

        return path;
    }

    // The key bindings of the editor over a file of overrides, with the commands recorded instead of the editor that does not exist.
    private static (ServiceProvider Provider, WorkbenchKeyBindings Keys) CreateKeys(string json, List<string> ran)
    {
        var services = new ServiceCollection();

        services.AddTombEditor(static () => null, json);

        ServiceProvider provider = services.BuildServiceProvider();
        var host = provider.GetRequiredService<CommandHost>();
        WorkbenchKeyBinding[] declarations = [.. new TombEditorKeyContributor(static () => KeyboardLayout.Qwerty).CreateKeyBindings(PrimaryModifierProfile.Windows)];
        WorkbenchKeyBindings keys = Task.Run(() => WorkbenchKeyBindings.CreateAsync(host, declarations, json, new TombEditorEditingFocus(static () => null))).GetAwaiter().GetResult();

        host.CommandRunCompleted += (_, e) => ran.Add(e.Request.CommandId);

        return (provider, keys);
    }
}
