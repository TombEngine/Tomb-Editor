using Keys = TombLib.Input.EditorKey;
using Nickelony.Toolkit.KeyBindings;
using System.ComponentModel;
using TombEditor.Commands;
using TombLib.Workbench.Wpf.Commands;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The shortcut texts that replace the three sources of the old hotkey text (the tool tip wrapper, the menu text and the toolbar tool tip), and the map from a key of a stroke back to the legacy key.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ShortcutTextsTests
{
    [TestMethod]
    public void TheTextIsEmptyUntilTheKeyBindingsAreAttached_AndThenFollowsThem()
    {
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        var texts = new ShortcutTexts();
        var changed = new List<string?>();

        texts.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.AreEqual(string.Empty, texts["SaveLevel"]);

        texts.Attach(rig.Keys);

        Assert.AreEqual("Item[]", changed.Single(), "Attaching refreshes every binding of the indexer.");
        Assert.AreEqual("Ctrl+S", texts["SaveLevel"]);
        Assert.AreEqual("Ctrl+Z", texts["Undo"]);
        Assert.AreEqual(string.Empty, texts["AddItem"], "A command with no key shows none.");

        var chord = new KeyChord(new KeyStroke(KeyCode.F9, KeyModifiers.None));

        Assert.AreEqual(KeyBindingOutcome.Succeeded, rig.Keys.Service.ApplyAsync("SaveLevel", [chord], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());

        Assert.AreEqual("F9", texts["SaveLevel"], "A rebinding shows at once.");
        Assert.IsTrue(changed.Count >= 2, "A rebinding refreshes the binding.");
    }

    [TestMethod]
    public void AttachingAgainFollowsTheNewKeyBindingsOnly()
    {
        using var first = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        using var second = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        var texts = new ShortcutTexts();
        int refreshes = 0;

        texts.PropertyChanged += (_, _) => refreshes++;
        texts.Attach(first.Keys);
        texts.Attach(second.Keys);

        refreshes = 0;

        Assert.AreEqual(KeyBindingOutcome.Succeeded, first.Keys.Service.ApplyAsync("SaveLevel", [new KeyChord(new KeyStroke(KeyCode.F9, KeyModifiers.None))], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());
        Assert.AreEqual(0, refreshes, "The first key bindings are not followed any more.");
        Assert.AreEqual("Ctrl+S", texts["SaveLevel"]);
    }

    [TestMethod]
    public void EveryKeyThatTheTableHoldsHasALegacyKeyThatMapsBack()
    {
        foreach (Keys key in EditorKeyMap.MappedKeys)
        {
            Assert.IsTrue(EditorKeyMap.TryCreateStroke(key | Keys.Control | Keys.Shift | Keys.Alt, out KeyStroke stroke), key.ToString());
            Assert.IsTrue(EditorKeyMap.TryGetEditorKey(stroke, out Keys back), key.ToString());
            Assert.AreEqual(key | Keys.Control | Keys.Shift | Keys.Alt, back, "The key and its modifiers survive the round trip.");
        }

        Assert.IsFalse(EditorKeyMap.TryGetEditorKey(new KeyStroke(KeyCode.A, KeyModifiers.Meta), out _), "The old table cannot hold the Windows key.");
    }

    [TestMethod]
    public void TheSplitHighlightKeysAreTheKeysOfTheNineCommands_AndFollowARebinding()
    {
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);

        CollectionAssert.AreEquivalent(
            new[] { Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5, Keys.D6, Keys.D7, Keys.D8, Keys.D9 },
            SplitHighlightKeys.Read(rig.Keys).ToArray());

        Assert.AreEqual(KeyBindingOutcome.Succeeded, rig.Keys.Service.ApplyAsync("HighlightSplit1", [new KeyChord(new KeyStroke(KeyCode.F9, KeyModifiers.Shift))], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());
        Assert.AreEqual(KeyBindingOutcome.Succeeded, rig.Keys.Service.ApplyAsync("HighlightSplit2", [new KeyChord(new KeyStroke(KeyCode.F13, KeyModifiers.None), new KeyStroke(KeyCode.F14, KeyModifiers.None))], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());

        Keys[] keys = [.. SplitHighlightKeys.Read(rig.Keys)];

        CollectionAssert.Contains(keys, Keys.F9 | Keys.Shift);
        CollectionAssert.DoesNotContain(keys, Keys.D1);
        CollectionAssert.DoesNotContain(keys, Keys.F13, "A chord of two strokes ends no highlight.");
        Assert.AreEqual(8, keys.Length);
    }

    [TestMethod]
    public void TheSplitHighlightKeysFollowARebindingAndOnlyTheKeyBindingsThatWereAttachedLast()
    {
        using var first = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        using var second = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        var split = new SplitHighlightKeys();

        split.Attach(first.Keys);
        split.Attach(second.Keys);

        Assert.AreEqual(9, split.Current.Count);
        Assert.AreEqual(KeyBindingOutcome.Succeeded, second.Keys.Service.ApplyAsync("HighlightSplit1", [new KeyChord(new KeyStroke(KeyCode.F9, KeyModifiers.None))], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());
        CollectionAssert.Contains(split.Current.ToArray(), Keys.F9, "The keys follow a rebinding.");

        Assert.AreEqual(KeyBindingOutcome.Succeeded, first.Keys.Service.ApplyAsync("HighlightSplit2", [new KeyChord(new KeyStroke(KeyCode.F10, KeyModifiers.None))], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());
        CollectionAssert.DoesNotContain(split.Current.ToArray(), Keys.F10, "The key bindings that were attached first are not followed any more.");
    }
}
