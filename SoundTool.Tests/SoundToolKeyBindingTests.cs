#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.KeyBindings;
using SoundTool.Commands;
using SoundTool.Settings;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;

namespace SoundTool.Tests;

/// <summary>
/// The shortcuts of SoundTool: the defaults the contributor declares, the file of the user's overrides, and the rule that Copy and Paste leave a text input alone.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolKeyBindingTests
{
    private static readonly KeyStroke CtrlN = new(KeyCode.N, KeyModifiers.Control);
    private static readonly KeyStroke CtrlS = new(KeyCode.S, KeyModifiers.Control);
    private static readonly KeyStroke CtrlC = new(KeyCode.C, KeyModifiers.Control);
    private static readonly KeyStroke CtrlV = new(KeyCode.V, KeyModifiers.Control);
    private static readonly KeyStroke F3 = new(KeyCode.F3, KeyModifiers.None);
    private static readonly KeyStroke F9 = new(KeyCode.F9, KeyModifiers.None);

    [TestMethod]
    public void TheDefaultsAreTheKeysOfTheEarlierWindow_AndTheMenusShowThem()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var keys = CreateKeys(host, new SoundEditingFocus(static () => null));

            Assert.AreEqual("Ctrl+N", keys.GetDisplayText(SoundToolCommandIds.FileNew));
            Assert.AreEqual("Ctrl+O", keys.GetDisplayText(SoundToolCommandIds.FileOpen));
            Assert.AreEqual("Ctrl+S", keys.GetDisplayText(SoundToolCommandIds.FileSave));
            Assert.AreEqual("Ctrl+Shift+S", keys.GetDisplayText(SoundToolCommandIds.FileSaveAs));
            Assert.AreEqual("Ctrl+C", keys.GetDisplayText(SoundToolCommandIds.SoundCopy));
            Assert.AreEqual("Ctrl+V", keys.GetDisplayText(SoundToolCommandIds.SoundPaste));
            StringAssert.StartsWith(keys.GetDisplayText(SoundToolCommandIds.SoundFindNext), "Ctrl+F");
            Assert.AreEqual(2, keys.Descriptors.Single(descriptor => descriptor.CommandId == SoundToolCommandIds.SoundFindNext).DefaultBindings.Count, "Ctrl+F and F3.");
            Assert.AreEqual(string.Empty, keys.GetDisplayText(SoundToolCommandIds.SfxUnpack), "A command without a default key shows none.");

            var shortcuts = host.Provider.GetRequiredService<ShortcutTexts>();

            Assert.AreEqual(string.Empty, shortcuts[SoundToolCommandIds.FileNew], "Nothing is shown before the key bindings are attached.");

            shortcuts.Attach(keys);

            Assert.AreEqual("Ctrl+N", shortcuts[SoundToolCommandIds.FileNew]);
            Assert.AreEqual(0, keys.FindUnknownCommands(host.Host.Catalog).Count, "Every key is bound to a command that exists.");
        });
    }

    [TestMethod]
    public void TheKeysRunTheCommandsThroughTheHost_AndAnUnavailableCommandLetsTheKeyThrough()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var keys = CreateKeys(host, new SoundEditingFocus(static () => null));
            var ran = Record(host);

            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(CtrlN));
            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(F3), "F3 is the second key of Find next.");
            CollectionAssert.AreEqual(new[] { SoundToolCommandIds.FileNew, SoundToolCommandIds.SoundFindNext }, ran);

            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(CtrlC), "No sound is selected, so Copy does not take the key.");
            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(CtrlV));
            Assert.AreEqual(2, ran.Count);

            host.ViewModel.CreateSound(1);

            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(CtrlV), "A sound is selected and no text input has the focus.");
            Assert.AreEqual(SoundToolCommandIds.SoundPaste, ran[^1]);
        });
    }

    [TestMethod]
    public void CopyAndPasteLeaveATextInputAlone_ButTheFileKeysDoNot()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            IInputElement? focused = new TextBox();
            var keys = CreateKeys(host, new SoundEditingFocus(() => focused));
            var ran = Record(host);

            host.ViewModel.CreateSound(1);

            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(CtrlC), "The text box keeps Ctrl+C for its text.");
            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(CtrlV), "The text box keeps Ctrl+V for its text.");
            Assert.AreEqual(0, ran.Count);

            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(CtrlS), "The file keys are global, as the window-level key bindings were.");
            Assert.AreEqual(SoundToolCommandIds.FileSave, ran.Single());

            focused = new Button();

            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(CtrlV), "Anywhere else the keys act on the sounds.");
        });
    }

    [TestMethod]
    public void ThePieceOfTheFocusThatCountsAsATextInput()
    {
        StaUiThread.Run(() =>
        {
            Assert.IsFalse(new SoundEditingFocus(static () => new TextBox()).IsEditorFocused);
            Assert.IsFalse(new SoundEditingFocus(static () => new RichTextBox()).IsEditorFocused, "Any TextBoxBase counts.");
            Assert.IsFalse(new SoundEditingFocus(static () => new PasswordBox()).IsEditorFocused);
            Assert.IsTrue(new SoundEditingFocus(static () => new DataGrid()).IsEditorFocused);
            Assert.IsTrue(new SoundEditingFocus(static () => new Button()).IsEditorFocused);
            Assert.IsTrue(new SoundEditingFocus(static () => null).IsEditorFocused);
        });
    }

    [TestMethod]
    public void TheOverrideFileChangesTheKeyAndSurvivesARestart()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var keys = CreateKeys(host, new SoundEditingFocus(static () => null), host.KeyBindingsFile);

            Assert.IsFalse(File.Exists(host.KeyBindingsFile), "The file is created when the first override is saved.");
            Assert.AreEqual(KeyBindingOutcome.Succeeded, keys.ApplyAsync(SoundToolCommandIds.FileSave, [new KeyChord(F9)], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());
            Assert.IsTrue(File.Exists(host.KeyBindingsFile));
            StringAssert.Contains(File.ReadAllText(host.KeyBindingsFile), SoundToolCommandIds.FileSave, "The file holds only the override, by command id.");
            Assert.AreEqual("SoundToolKeyBindings.json", Path.GetFileName(SoundToolUserData.KeyBindingsFile));

            using var restarted = new SoundToolTestHost();
            File.Copy(host.KeyBindingsFile, restarted.KeyBindingsFile);

            var reloaded = CreateKeys(restarted, new SoundEditingFocus(static () => null), restarted.KeyBindingsFile);
            var ran = Record(restarted);

            Assert.AreEqual("F9", reloaded.GetDisplayText(SoundToolCommandIds.FileSave), "The menu shows the key in force.");
            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, reloaded.Dispatch(CtrlS), "The default key no longer runs the command.");
            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, reloaded.Dispatch(F9));
            Assert.AreEqual(SoundToolCommandIds.FileSave, ran.Single());
            Assert.AreEqual("Ctrl+N", reloaded.GetDisplayText(SoundToolCommandIds.FileNew), "The other commands keep their defaults.");
        });
    }

    [TestMethod]
    public void AUserCanBindACommandThatHasNoDefaultKey_ThroughTheFileOfTheCompositionRoot()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var first = CreateKeys(host, new SoundEditingFocus(static () => null), host.KeyBindingsFile);

            Assert.AreEqual(KeyBindingOutcome.Succeeded, first.ApplyAsync(SoundToolCommandIds.SoundIncludeAll, [new KeyChord(F9)], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());

            var keys = Task.Run(() => host.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync()).GetAwaiter().GetResult();

            Assert.AreEqual("F9", keys.GetDisplayText(SoundToolCommandIds.SoundIncludeAll), "The factory of the composition root reads the file of the key bindings.");
        });
    }

    private static List<string> Record(SoundToolTestHost host)
    {
        var ran = new List<string>();

        host.Host.CommandRunCompleted += (_, e) => ran.Add(e.Request.CommandId);

        return ran;
    }

    // The key bindings as the composition root declares them, over a probe that the test controls.
    internal static WorkbenchKeyBindings CreateKeys(SoundToolTestHost host, IEditorFocusProbe focus, string? path = null)
    {
        WorkbenchKeyBinding[] declarations = [.. host.Provider.GetServices<IKeyBindingContributor>().SelectMany(contributor => contributor.CreateKeyBindings(PrimaryModifierProfile.Windows))];

        return Task.Run(() => WorkbenchKeyBindings.CreateAsync(host.Host, declarations, path ?? host.KeyBindingsFile + ".unused", focus)).GetAwaiter().GetResult();
    }
}
