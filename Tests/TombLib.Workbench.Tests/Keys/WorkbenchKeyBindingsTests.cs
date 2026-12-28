using System.IO;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Keys;

[TestClass]
public class WorkbenchKeyBindingsTests
{
    [TestMethod]
    public async Task Dispatch_RunsAGlobalCommandWhereverTheFocusIs()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        kit.Focus.IsEditorFocused = false;

        Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(KeyTestKit.F5));
        Assert.AreEqual(1, kit.RunsOf("build.run"));

        kit.Focus.IsEditorFocused = true;

        Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(KeyTestKit.F5));
        Assert.AreEqual(2, kit.RunsOf("build.run"), "The editor tier answers every command while an editor has the focus.");
    }

    [TestMethod]
    public async Task Dispatch_LetsAnEditorCommandFallThroughOutsideAnEditor()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        kit.Focus.IsEditorFocused = false;

        Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(KeyTestKit.F6), "A text box elsewhere keeps its own keys.");
        Assert.AreEqual(0, kit.RunsOf("edit.comment"));

        kit.Focus.IsEditorFocused = true;

        Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(KeyTestKit.F6));
        Assert.AreEqual(1, kit.RunsOf("edit.comment"));
    }

    [TestMethod]
    public async Task Dispatch_LeavesACommandOutsideTextToTheTextThatHasTheFocus()
    {
        var kit = new KeyTestKit { CommentScope = KeyScope.OutsideText };
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        kit.Focus.IsEditorFocused = false;
        kit.Focus.IsTextFocused = true;

        Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(KeyTestKit.F6));
        Assert.AreEqual(0, kit.RunsOf("edit.comment"));

        kit.Focus.IsTextFocused = false;

        Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(KeyTestKit.F6));
        Assert.AreEqual(1, kit.RunsOf("edit.comment"));
    }

    [TestMethod]
    public async Task Dispatch_LetsAnUnavailableCommandFallThroughInEveryTier()
    {
        var kit = new KeyTestKit { EditorCommandAvailable = false };
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        kit.Focus.IsEditorFocused = true;

        Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(KeyTestKit.F7), "An editing command with nothing to act on does not eat the key.");
        Assert.AreEqual(0, kit.RunsOf("edit.cut"));

        kit.EditorCommandAvailable = true;

        Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(KeyTestKit.F7));
    }

    [TestMethod]
    public async Task Dispatch_AsksTheRuleOfTheKeys_WhichDoesNotKeepTheCommandFromRunning()
    {
        var kit = new KeyTestKit();
        bool works = false;
        WorkbenchKeyBindings keys = await kit.CreateAsync(extra: [new("view.middle", KeyScope.Global, [new KeyStroke(KeyCode.F12, KeyModifiers.None)]) { AreKeysAvailable = () => works }]);
        var stroke = new KeyStroke(KeyCode.F12, KeyModifiers.None);

        foreach (bool isInEditor in new[] { false, true })
        {
            kit.Focus.IsEditorFocused = isInEditor;
            works = false;
            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(stroke));

            works = true;
            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(stroke));
        }

        works = false;
        Assert.IsTrue(kit.Host.CanRun("view.middle"), "A menu and a button run it.");
        Assert.AreEqual(2, kit.RunsOf("view.middle"));
    }

    [TestMethod]
    public async Task Dispatch_DoesNotRunACommandThatIsNotInTheCatalog()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync(extra: [WorkbenchKeyBinding.Create("module.unknown", KeyScope.Global, new KeyStroke(KeyCode.F12, KeyModifiers.None))]);

        Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(new KeyStroke(KeyCode.F12, KeyModifiers.None)), "The command of an inactive module is declared but not registered.");
    }

    [TestMethod]
    public async Task Dispatch_BuffersAChordOnlyInTheTierThatCanRunIt()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        kit.Focus.IsEditorFocused = false;

        Assert.AreEqual(KeyStrokeDispatchOutcome.Pending, keys.Dispatch(KeyTestKit.F9), "view.open is global and starts with F9.");
        Assert.IsTrue(keys.HasPendingChord);
        Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(KeyTestKit.F10));
        Assert.AreEqual(1, kit.RunsOf("view.open"));
        Assert.IsFalse(keys.HasPendingChord);

        Assert.AreEqual(KeyStrokeDispatchOutcome.Pending, keys.Dispatch(KeyTestKit.F9));
        Assert.AreEqual(KeyStrokeDispatchOutcome.Abandoned, keys.Dispatch(KeyTestKit.F9), "tab.next (F9, F9) is an editor command, so outside an editor the wrong stroke ends the chord.");
        Assert.AreEqual(0, kit.RunsOf("tab.next"));

        kit.Focus.IsEditorFocused = true;

        Assert.AreEqual(KeyStrokeDispatchOutcome.Pending, keys.Dispatch(KeyTestKit.F9));
        Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(KeyTestKit.F9));
        Assert.AreEqual(1, kit.RunsOf("tab.next"));
    }

    [TestMethod]
    public async Task CancelPendingChord_AbandonsAChordInProgress()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        keys.Dispatch(KeyTestKit.F9);
        keys.CancelPendingChord();

        Assert.IsFalse(keys.HasPendingChord);
        Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(KeyTestKit.F10));
    }

    [TestMethod]
    public async Task Dispatch_ReadsAStrokeByPositionFromThePlaceOfTheKey()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        // A layout where the place of the left bracket types another character (the press carries the place alone, as a dead key does).
        var byPlace = new KeyPress(key: null, position: KeyCode.LeftBracket, KeyModifiers.Alt);

        Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(byPlace));
        Assert.AreEqual(1, kit.RunsOf("view.back"));

        var otherKeyAtThePlace = new KeyPress(key: KeyCode.A, position: KeyCode.LeftBracket, KeyModifiers.Alt);

        Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(otherKeyAtThePlace), "The character of the key does not matter to a binding by position.");
        Assert.AreEqual(2, kit.RunsOf("view.back"));

        var otherPlace = new KeyPress(key: KeyCode.LeftBracket, position: KeyCode.RightBracket, KeyModifiers.Alt);

        Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(otherPlace), "A binding by position is not a binding by character.");
    }

    [TestMethod]
    public async Task ObserveLayout_ChangesTheShortcutTextOfAPositionBindingAndStopsWithItsHandle()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();
        var raised = new List<BindingsChangedEventArgs>();

        keys.BindingsChanged += (_, e) => raised.Add(e);

        string before = keys.GetDisplayText("view.back");

        var source = new FakeKeyLayoutSource();
        var azerty = new KeyLayout(
            new Dictionary<KeyCode, KeyCode> { [KeyCode.LeftBracket] = KeyCode.A },
            new Dictionary<KeyCode, string> { [KeyCode.A] = "A" });

        IDisposable observation = keys.ObserveLayout(source);

        source.Current = azerty;

        string observed = keys.GetDisplayText("view.back");

        observation.Dispose();

        string after = keys.GetDisplayText("view.back");

        Assert.AreNotEqual(before, observed, "The text names the key that the layout in use has at the place.");
        Assert.AreEqual(before, after, "Without a source the service reads US QWERTY again.");
        Assert.IsTrue(raised.Count >= 2, "The service tells every surface that the text changed.");
    }

    [TestMethod]
    public async Task GetDisplayText_UsesTheDisplayProfileOfThePlatform()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        Assert.AreEqual("F5", keys.GetDisplayText("build.run"));
        Assert.AreEqual(string.Empty, keys.GetDisplayText("tab.back"), "A command with no binding shows no shortcut.");
        Assert.AreEqual("F5", keys.GetDisplayText(KeyTestKit.F5));
    }

    [TestMethod]
    public async Task FindUnknownCommands_ReturnsTheKeyOfACommandTheCatalogLacks()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync(extra: [WorkbenchKeyBinding.Create("module.unknown", KeyScope.Global)]);

        IReadOnlyList<string> unknown = keys.FindUnknownCommands(kit.Host.Catalog);

        CollectionAssert.AreEqual(new[] { "module.unknown" }, unknown.ToArray());
    }

    [TestMethod]
    public async Task CreateAsync_RefusesTwoCommandsOnOneChord()
    {
        var kit = new KeyTestKit();

        ArgumentException exception = await Assert.ThrowsExceptionAsync<ArgumentException>(
            () => kit.CreateAsync(extra: [WorkbenchKeyBinding.Create("module.clash", KeyScope.Global, KeyTestKit.F5)]));

        StringAssert.Contains(exception.Message, "build.run", "The message names the command that owns the chord.");
        StringAssert.Contains(exception.Message, "module.clash", "The message names the command that claimed it again.");
        StringAssert.Contains(exception.Message, "F5");
    }

    [TestMethod]
    public async Task Overrides_PersistToTheJsonFileAndSurviveARestart()
    {
        string folder = CreateTemporaryFolder();
        string path = Path.Combine(folder, "keybindings.json");

        try
        {
            var kit = new KeyTestKit();
            WorkbenchKeyBindings keys = await kit.CreateAsync(path: path);

            KeyBindingOutcome outcome = await keys.Service.ApplyAsync("build.run", [new KeyChord(KeyTestKit.F10)]);

            Assert.AreEqual(KeyBindingOutcome.Succeeded, outcome);
            Assert.IsTrue(File.Exists(path), "The override file is written when a binding is saved.");
            StringAssert.Contains(File.ReadAllText(path), "build.run");

            var restarted = new KeyTestKit();
            WorkbenchKeyBindings reloaded = await restarted.CreateAsync(path: path);

            Assert.AreEqual("F10", reloaded.GetDisplayText("build.run"));
            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, reloaded.Dispatch(KeyTestKit.F5), "The old default no longer runs the command.");
            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, reloaded.Dispatch(KeyTestKit.F10));
            Assert.AreEqual(1, restarted.RunsOf("build.run"));

            Assert.AreEqual(KeyBindingOutcome.Succeeded, await reloaded.Service.ResetAsync("build.run"));

            var afterReset = await new KeyTestKit().CreateAsync(path: path);

            Assert.AreEqual("F5", afterReset.GetDisplayText("build.run"), "A reset is persisted too.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public async Task Overrides_RefuseAChordThatAnotherCommandHoldsUnlessTheUserTakesItOver()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        KeyBindingOutcome refused = await keys.Service.ApplyAsync("build.run", [new KeyChord(KeyTestKit.F8)]);
        KeyBindingOutcome taken = await keys.Service.ApplyAsync("build.run", [new KeyChord(KeyTestKit.F8)], KeyBindingConflictPolicy.Replace);

        Assert.AreNotEqual(KeyBindingOutcome.Succeeded, refused);
        Assert.AreEqual(KeyBindingOutcome.Succeeded, taken);
        Assert.AreEqual(string.Empty, keys.GetDisplayText("view.problems"), "The command that lost the chord has none now.");
    }

    [TestMethod]
    public async Task CreateAsync_KeepsTheDefaultsAndTheFileWhenTheFileIsRejected()
    {
        string folder = CreateTemporaryFolder();
        string path = Path.Combine(folder, "keybindings.json");

        try
        {
            const string Rejected = "{ \"version\": 99, \"entries\": [] }";

            File.WriteAllText(path, Rejected);

            var kit = new KeyTestKit();
            WorkbenchKeyBindings keys = await kit.CreateAsync(path: path);

            Assert.IsNotNull(keys.RejectionReason, "The studio can tell the user why the shortcuts are the defaults.");
            Assert.AreEqual("F5", keys.GetDisplayText("build.run"));

            KeyBindingOutcome outcome = await keys.Service.ApplyAsync("build.run", [new KeyChord(KeyTestKit.F10)]);

            Assert.AreNotEqual(KeyBindingOutcome.Succeeded, outcome, "A rebinding is refused while the file is rejected.");
            Assert.AreEqual(Rejected, File.ReadAllText(path), "The file stays as the user wrote it.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public async Task CreateAsync_StartsFromTheDefaultsWithoutAHostRejectionWhenTheFileCannotBeOpenedNow_AndARebindingSavesOnceItIsFree()
    {
        string folder = CreateTemporaryFolder();
        string path = Path.Combine(folder, "keybindings.json");

        try
        {
            // An earlier session saved a rebinding.
            var earlier = new KeyTestKit();
            WorkbenchKeyBindings saved = await earlier.CreateAsync(path: path);

            Assert.AreEqual(KeyBindingOutcome.Succeeded, await saved.Service.ApplyAsync("build.run", [new KeyChord(KeyTestKit.F10)]));

            var kit = new KeyTestKit();
            WorkbenchKeyBindings keys;

            // Another process holds the file while the shortcuts start: nothing is wrong with the file, so the host does not reject the store for the session.
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                keys = await kit.CreateAsync(path: path);

                Assert.IsNotNull(keys.RejectionReason, "The store names the error that kept it from reading the file, until a load reads it.");
                Assert.AreEqual("F5", keys.GetDisplayText("build.run"), "The default shortcuts apply for the moment.");
                Assert.AreNotEqual(KeyBindingOutcome.Succeeded, await keys.Service.ApplyAsync("build.run", [new KeyChord(KeyTestKit.F10)]), "A rebinding is refused until the file can be read.");
            }

            // The file is free: a reload reads it, and a rebinding is saved again.
            Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.Service.ReloadAsync());
            Assert.IsNull(keys.RejectionReason, "The load that read the file cleared the reason.");
            Assert.AreEqual("F10", keys.GetDisplayText("build.run"), "The file of the earlier session applies.");
            Assert.AreEqual(KeyBindingOutcome.Succeeded, await keys.Service.ApplyAsync("tab.back", [new KeyChord(KeyTestKit.F5)]));
            StringAssert.Contains(File.ReadAllText(path), "tab.back", StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string CreateTemporaryFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "workbench-keys-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(folder);

        return folder;
    }
}
