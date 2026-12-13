using Nickelony.Toolkit.KeyBindings;
using TombEditor.Commands;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The working copy of the keyboard dialog: edits, conflicts, and what is written through the key binding service when the user presses OK.
/// </summary>
[TestClass]
[DoNotParallelize]
public class KeyBindingEditSessionTests
{
    private static readonly KeyChord F9 = new(new KeyStroke(KeyCode.F9, KeyModifiers.None));
    private static readonly KeyChord F10 = new(new KeyStroke(KeyCode.F10, KeyModifiers.None));
    private static readonly KeyChord F11 = new(new KeyStroke(KeyCode.F11, KeyModifiers.None));

    [TestMethod]
    public void TheSessionStartsFromTheKeysInForce_AndShowsThemAsText()
    {
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        var session = new KeyBindingEditSession(rig.Keys);

        Assert.AreEqual("Ctrl+S", session.GetText("SaveLevel"));
        Assert.AreEqual(string.Empty, session.GetText("AddItem"));
        Assert.AreEqual(string.Empty, session.GetText("NoSuchCommand"));
        Assert.AreEqual(0, session.FindConflicts().Count);
    }

    [TestMethod]
    public void EditsChangeTheWorkingCopyAndNothingElse_UntilApply()
    {
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        var session = new KeyBindingEditSession(rig.Keys);

        Assert.IsTrue(session.Add("AddItem", F9));
        Assert.IsFalse(session.Add("AddItem", F9), "The same key twice is no change.");
        Assert.IsFalse(session.Add("NoSuchCommand", F9));

        session.Replace("SaveLevel", F10);
        session.Clear("Undo");

        Assert.AreEqual("F9", session.GetText("AddItem"));
        Assert.AreEqual("F10", session.GetText("SaveLevel"));
        Assert.AreEqual(string.Empty, session.GetText("Undo"));
        Assert.AreEqual("Ctrl+S", rig.Keys.GetDisplayText("SaveLevel"), "The key bindings are not touched before ApplyAsync.");
    }

    [TestMethod]
    public void ApplyWritesOnlyTheCommandsThatChanged_AndAFileIsMadeForThem()
    {
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        var session = new KeyBindingEditSession(rig.Keys);

        session.Add("AddItem", F9);
        session.Replace("SaveLevel", F10);
        session.Clear("Undo");

        KeyBindingEditResult result = session.ApplyAsync().GetAwaiter().GetResult();

        Assert.IsTrue(result.Succeeded);
        Assert.AreEqual("F9", rig.Keys.GetDisplayText("AddItem"));
        Assert.AreEqual("F10", rig.Keys.GetDisplayText("SaveLevel"));
        Assert.AreEqual(string.Empty, rig.Keys.GetDisplayText("Undo"));
        Assert.AreEqual("Ctrl+Y", rig.Keys.GetDisplayText("Redo"), "A command that was not edited keeps its keys.");
    }

    [TestMethod]
    public void AKeyThatTwoCommandsHoldIsAConflict_AndApplyWritesNothing()
    {
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        var session = new KeyBindingEditSession(rig.Keys);

        session.Add("AddItem", F9);
        session.Add("Undo", F9);

        KeyBindingConflict conflict = session.FindConflicts().Single();

        Assert.AreEqual(F9, conflict.Chord);
        CollectionAssert.AreEquivalent(new[] { "AddItem", "Undo" }, new[] { conflict.First, conflict.Second });

        KeyBindingEditResult result = session.ApplyAsync().GetAwaiter().GetResult();

        Assert.IsFalse(result.Succeeded);
        Assert.AreEqual(KeyBindingOutcome.Conflict, result.Outcome);
        Assert.AreEqual(1, result.Conflicts.Count);
        Assert.AreEqual(string.Empty, rig.Keys.GetDisplayText("AddItem"), "Nothing was written.");
        Assert.AreEqual("Ctrl+Z", rig.Keys.GetDisplayText("Undo"));

        session.Clear("Undo");

        Assert.IsTrue(session.ApplyAsync().GetAwaiter().GetResult().Succeeded, "The user takes the key from one command and presses OK again.");
    }

    [TestMethod]
    public void AKeyCanMoveFromOneCommandToAnother_InOneApply()
    {
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        var session = new KeyBindingEditSession(rig.Keys);
        KeyChord ctrlS = rig.Keys.Service.GetBindings("SaveLevel").Single();

        session.Clear("SaveLevel");
        session.Add("OpenLevel", ctrlS);
        session.Replace("SaveLevelAs", F9);

        Assert.IsTrue(session.ApplyAsync().GetAwaiter().GetResult().Succeeded);
        StringAssert.Contains(rig.Keys.GetDisplayText("OpenLevel"), "Ctrl+S", "OpenLevel holds the key now, besides its own.");
        Assert.AreEqual(string.Empty, rig.Keys.GetDisplayText("SaveLevel"));
        Assert.AreEqual("F9", rig.Keys.GetDisplayText("SaveLevelAs"));
    }

    [TestMethod]
    public void RestoreDefaultsGivesEveryCommandItsDefaultKeys_AndLeavesNoOverride()
    {
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        var first = new KeyBindingEditSession(rig.Keys);

        first.Replace("SaveLevel", F10);
        first.Add("AddItem", F9);

        Assert.IsTrue(first.ApplyAsync().GetAwaiter().GetResult().Succeeded);

        var second = new KeyBindingEditSession(rig.Keys);

        second.RestoreDefaults();

        Assert.AreEqual("Ctrl+S", second.GetText("SaveLevel"));
        Assert.AreEqual(string.Empty, second.GetText("AddItem"));
        Assert.IsTrue(second.ApplyAsync().GetAwaiter().GetResult().Succeeded);
        Assert.AreEqual("Ctrl+S", rig.Keys.GetDisplayText("SaveLevel"));
        Assert.AreEqual(string.Empty, rig.Keys.GetDisplayText("AddItem"));
    }

    [TestMethod]
    public void ACommandThatEndsWithItsDefaultKeysCarriesNoOverride()
    {
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        var first = new KeyBindingEditSession(rig.Keys);

        first.Replace("SaveLevel", F10);
        first.Add("AddItem", F11);

        Assert.IsTrue(first.ApplyAsync().GetAwaiter().GetResult().Succeeded);

        var second = new KeyBindingEditSession(rig.Keys);

        second.Replace("SaveLevel", rig.Keys.Descriptors.Single(static descriptor => descriptor.CommandId == "SaveLevel").DefaultBindings[0]);

        Assert.IsTrue(second.ApplyAsync().GetAwaiter().GetResult().Succeeded);
        Assert.AreEqual("Ctrl+S", rig.Keys.GetDisplayText("SaveLevel"));
        Assert.AreEqual("F11", rig.Keys.GetDisplayText("AddItem"), "The other override stays.");
    }

    [TestMethod]
    public void AFailedSaveNamesTheReasonThatTheFileWasRefused_AndNoCommandWhenNoneFailed()
    {
        // A file that is no JSON: the key bindings keep the defaults, and every save is refused until the file is fixed.
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty, "this is not json");
        var session = new KeyBindingEditSession(rig.Keys, () => rig.Keys.RejectionReason);

        Assert.IsNotNull(rig.Keys.RejectionReason);

        session.Add("AddItem", F9);

        KeyBindingEditResult result = session.ApplyAsync().GetAwaiter().GetResult();

        Assert.IsFalse(result.Succeeded);
        Assert.AreEqual(rig.Keys.RejectionReason, result.Description, "The user is told why, not the name of an outcome.");

        // Every key back to its defaults fails the same way, with no command to name.
        var reset = new KeyBindingEditSession(rig.Keys);

        reset.RestoreDefaults();
        reset.Add("AddItem", F9);

        KeyBindingEditResult withoutReason = reset.ApplyAsync().GetAwaiter().GetResult();

        Assert.IsFalse(withoutReason.Succeeded);
        StringAssert.Contains(withoutReason.Description, "the file could not be written");
        Assert.IsFalse(withoutReason.Description.Contains(withoutReason.Outcome.ToString(), StringComparison.Ordinal), "The user reads words, not the name of an outcome.");
    }

    [TestMethod]
    public void ApplyingNothingChangesNothing()
    {
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);

        Assert.IsTrue(new KeyBindingEditSession(rig.Keys).ApplyAsync().GetAwaiter().GetResult().Succeeded);
    }
}
