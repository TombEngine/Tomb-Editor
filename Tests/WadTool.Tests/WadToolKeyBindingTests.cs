using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using TestSupport;
using TombLib.Wad;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Input;
using TombLib.WPF.Controls.Rendering;
using WadTool.Commands;
using WadTool.Settings;

namespace WadTool.Tests;

/// <summary>
/// The shortcuts of WadTool: the defaults that the contributor declares (they are the keys of the earlier window, exactly), the file of the user's overrides, and the rule that
/// the key Delete works in the destination tree only.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolKeyBindingTests
{
    private static readonly KeyStroke CtrlS = new(KeyCode.S, KeyModifiers.Control);
    private static readonly KeyStroke CtrlShiftS = new(KeyCode.S, KeyModifiers.Control | KeyModifiers.Shift);
    private static readonly KeyStroke Delete = new(KeyCode.Delete, KeyModifiers.None);
    private static readonly KeyStroke F9 = new(KeyCode.F9, KeyModifiers.None);

    // The pinned defaults: the command, the scope of its key and the key. The six keys of the window and Delete are all that the earlier window had.
    private static readonly (string Id, KeyScope Scope, string Text, int Count)[] s_defaults =
    [
        (WadToolCommandIds.FileNew, KeyScope.Global, "Ctrl+N", 1),
        (WadToolCommandIds.FileOpenSource, KeyScope.Global, "Ctrl+O", 1),
        (WadToolCommandIds.FileOpenDestination, KeyScope.Global, "Ctrl+Shift+O", 1),
        (WadToolCommandIds.ReferenceLoad, KeyScope.Global, "Ctrl+Alt+O", 1),
        (WadToolCommandIds.FileSave, KeyScope.Global, "Ctrl+S", 1),
        (WadToolCommandIds.FileSaveAs, KeyScope.Global, "Ctrl+Shift+S", 1),
        (WadToolCommandIds.ObjectDelete, KeyScope.Editor, "Delete", 1),

        // The undo and redo of the destination wad are new: the main window had no undo key (the animation editor and the mesh editor have their own, in their windows).
        ("edit.undo", KeyScope.OutsideText, "Ctrl+Z", 1),
        ("edit.redo", KeyScope.OutsideText, "Ctrl+Y / Ctrl+Shift+Z", 2)
    ];

    [TestMethod]
    public void TheDefaultsAreTheKeysOfTheEarlierWindow_AndNoOtherCommandHasAKey()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var keys = CreateKeys(host, new WadTreeFocus(static () => null, static () => null));
            var shortcuts = host.Provider.GetRequiredService<ShortcutTexts>();

            Assert.AreEqual(string.Empty, shortcuts[WadToolCommandIds.FileSave], "Nothing is shown before the key bindings are attached.");

            shortcuts.Attach(keys);

            foreach (var (id, _, text, _) in s_defaults)
            {
                Assert.AreEqual(text, keys.GetDisplayText(id), id);
                Assert.AreEqual(text, shortcuts[id], id + " as the menu shows it.");
            }

            var declared = host.Provider.GetServices<IKeyBindingContributor>()
                .SelectMany(contributor => contributor.CreateKeyBindings(PrimaryModifierProfile.Windows))
                .ToDictionary(binding => binding.CommandId);

            foreach (var (id, scope, _, count) in s_defaults)
            {
                Assert.AreEqual(scope, declared[id].Scope, id + " has the scope of its key.");
                Assert.AreEqual(count, declared[id].DefaultBindings.Count, id);
            }

            foreach (var binding in declared.Values.Where(binding => s_defaults.All(entry => entry.Id != binding.CommandId)))
                Assert.AreEqual(0, binding.DefaultBindings.Count, binding.CommandId + " had no key, and has none.");

            Assert.AreEqual(0, keys.FindUnknownCommands(host.Host.Catalog).Count, "Every key is bound to a command that exists.");
        });
    }

    [TestMethod]
    public void TheKeysOfTheWindowWorkInATextBox_AsTheyDid()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TemporaryFolder();
            using var host = new WadToolTestHost();

            OpenSavableWad(host, folder);

            IInputElement? focused = new TextBox();
            var keys = CreateKeys(host, new WadTreeFocus(() => focused, static () => null));
            var ran = Record(host);

            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(CtrlS), "Ctrl+S saves while a text box has the focus.");
            CollectionAssert.AreEqual(new[] { WadToolCommandIds.FileSave }, ran);
            Assert.IsFalse(host.Wads.HasUnsavedChanges);
            Assert.IsTrue(File.Exists(host.Wads.Destination.FileName));
        });
    }

    [TestMethod]
    public void AKeyOfAnUnavailableCommandIsLeftToTheControl()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var keys = CreateKeys(host, new WadTreeFocus(static () => null, static () => null));
            var ran = Record(host);

            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(CtrlS), "Nothing is open, so Ctrl+S is not swallowed.");
            Assert.AreEqual(0, ran.Count);
        });
    }

    [TestMethod]
    public void DeleteWorksInTheDestinationTreeOnly()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            host.Wads.Destination = WadFixture.Create();
            host.SelectInTree(WadArea.Destination, [new WadMoveableId(35)]);

            var tree = new StackPanel();
            var insideTree = new Button();
            var textInsideTree = new TextBox();
            var comboInsideTree = new ComboBox();
            var outside = new Button();

            tree.Children.Add(insideTree);
            tree.Children.Add(textInsideTree);
            tree.Children.Add(comboInsideTree);

            IInputElement? focused = insideTree;
            var keys = CreateKeys(host, new WadTreeFocus(() => focused, () => tree));
            var ran = Record(host);

            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(Delete), "In the tree, Delete deletes.");
            Assert.AreEqual(1, ran.Count(id => id == WadToolCommandIds.ObjectDelete));

            foreach (IInputElement? elsewhere in new IInputElement?[] { textInsideTree, comboInsideTree, outside, null })
            {
                focused = elsewhere;

                Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(Delete), "A text box of the tree, the 3D view, the source tree and the rest of the window keep Delete.");
            }

            Assert.AreEqual(1, ran.Count(id => id == WadToolCommandIds.ObjectDelete));
        });
    }

    [TestMethod]
    public void ThePieceOfTheFocusThatCountsAsTheTree()
    {
        StaUiThread.Run(() =>
        {
            var tree = new Border();
            var content = new StackPanel();
            var nested = new Button();

            tree.Child = content;
            content.Children.Add(nested);

            Assert.IsTrue(new WadTreeFocus(() => nested, () => tree).IsEditorFocused, "Anything inside the tree counts.");
            Assert.IsTrue(new WadTreeFocus(() => tree, () => tree).IsEditorFocused, "The tree itself counts.");
            Assert.IsFalse(new WadTreeFocus(() => new Button(), () => tree).IsEditorFocused);
            Assert.IsFalse(new WadTreeFocus(() => nested, static () => null).IsEditorFocused, "Without a tree nothing counts.");
            Assert.IsFalse(new WadTreeFocus(() => new PasswordBox(), () => tree).IsEditorFocused);
            Assert.IsFalse(new WadTreeFocus(static () => null, () => tree).IsEditorFocused);
        });
    }

    [TestMethod]
    public void TheOverrideFileChangesTheKeyAndSurvivesARestart()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TemporaryFolder();
            using var host = new WadToolTestHost();

            OpenSavableWad(host, folder);

            var keys = CreateKeys(host, new WadTreeFocus(static () => null, static () => null), host.KeyBindingsFile);

            Assert.IsFalse(File.Exists(host.KeyBindingsFile), "The file is created when the first override is saved.");
            Assert.AreEqual(KeyBindingOutcome.Succeeded, keys.Service.ApplyAsync(WadToolCommandIds.FileSave, [new KeyChord(F9)]).GetAwaiter().GetResult());
            Assert.IsTrue(File.Exists(host.KeyBindingsFile));
            StringAssert.Contains(File.ReadAllText(host.KeyBindingsFile), WadToolCommandIds.FileSave, "The file holds only the override, by command id.");
            Assert.AreEqual("WadToolKeyBindings.json", Path.GetFileName(WadToolUserData.KeyBindingsFile));

            using var restarted = new WadToolTestHost();

            OpenSavableWad(restarted, folder);
            File.Copy(host.KeyBindingsFile, restarted.KeyBindingsFile);

            var reloaded = CreateKeys(restarted, new WadTreeFocus(static () => null, static () => null), restarted.KeyBindingsFile);
            var ran = Record(restarted);

            Assert.AreEqual("F9", reloaded.GetDisplayText(WadToolCommandIds.FileSave), "The menu shows the key in force.");
            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, reloaded.Dispatch(CtrlS), "The default key no longer runs the command.");
            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, reloaded.Dispatch(F9));
            Assert.AreEqual(WadToolCommandIds.FileSave, ran.Single());
            Assert.AreEqual("Ctrl+N", reloaded.GetDisplayText(WadToolCommandIds.FileNew), "The other commands keep their defaults.");
        });
    }

    [TestMethod]
    public void AUserCanBindACommandThatHasNoDefaultKey_ThroughTheFileOfTheCompositionRoot()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var first = CreateKeys(host, new WadTreeFocus(static () => null, static () => null), host.KeyBindingsFile);

            Assert.AreEqual(KeyBindingOutcome.Succeeded, first.Service.ApplyAsync(WadToolCommandIds.ToolsOptions, [new KeyChord(F9)]).GetAwaiter().GetResult());

            var keys = Task.Run(() => host.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync()).GetAwaiter().GetResult();

            Assert.AreEqual("F9", keys.GetDisplayText(WadToolCommandIds.ToolsOptions), "The factory of the composition root reads the file of the key bindings.");
        });
    }

    [TestMethod]
    public void TheViewportOfTheThreeDimensionalViewRaisesTheKeysThatTheRouterOfTheWindowSees()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            // About opens a dialog of the fake, so the key can be pressed in the test.
            var keys = CreateKeys(host, new WadTreeFocus(static () => null, static () => null), host.KeyBindingsFile);

            Assert.AreEqual(KeyBindingOutcome.Succeeded, keys.Service.ApplyAsync(WadToolCommandIds.HelpAbout, [new KeyChord(F9)]).GetAwaiter().GetResult());

            // The window of the program has the viewport (an HwndHost) as a child, and the router is attached to the window and sees what the viewport raises. The test uses
            // the root of a presentation source that has no visible window, which is what the viewport needs to raise routed events.
            var root = new Grid();
            var viewport = new RenderingPanel();

            root.Children.Add(viewport);

            using var source = new HwndSource(new HwndSourceParameters("WadToolKeyTest") { WindowStyle = 0, Width = 10, Height = 10 }) { RootVisual = root };

            using var router = new WorkbenchKeyRouter(keys);
            using var attachment = router.Attach(root);
            var ran = Record(host);

            // The method of the viewport that turns a key message into the routed events of WPF, which it raises from itself. The third argument says that WPF has not raised them yet.
            var dispatch = typeof(RenderingPanel).GetMethod("DispatchKey", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new AssertFailedException("The viewport has no DispatchKey.");
            object?[] arguments = [(int)KeyInterop.VirtualKeyFromKey(Key.F9), true, false, false];

            dispatch.Invoke(viewport, arguments);

            Assert.AreEqual(true, arguments[3], "The router took the key. Source: " + (PresentationSource.FromVisual(viewport) is null ? "none" : "yes") + ", ran: " + string.Join(",", ran));
            CollectionAssert.AreEqual(new[] { WadToolCommandIds.HelpAbout }, ran, "A key of the 3D view runs the command, as a key of any other control does.");
            CollectionAssert.AreEqual(new[] { "ShowAbout" }, host.Dialogs.Requests.ToArray());
        });
    }

    // A destination wad with a file in a folder of the test and unsaved changes, so that Save writes the file and asks nothing.
    private static void OpenSavableWad(WadToolTestHost host, TemporaryFolder folder)
    {
        var wad = WadFixture.Create();

        wad.FileName = Path.Combine(folder.Path, "savable.wad2");
        host.Wads.Destination = wad;
        host.Wads.MarkUnsaved();
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wadtool-keys-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
            => Directory.Delete(Path, recursive: true);
    }

    private static List<string> Record(WadToolTestHost host)
    {
        var ran = new List<string>();

        host.Host.CommandRunCompleted += (_, e) => ran.Add(e.Request.CommandId);

        return ran;
    }

    // The key bindings as the composition root declares them, over a probe that the test controls.
    internal static WorkbenchKeyBindings CreateKeys(WadToolTestHost host, IEditorFocusProbe focus, string? path = null)
    {
        WorkbenchKeyBinding[] declarations = [.. host.Provider.GetServices<IKeyBindingContributor>().SelectMany(contributor => contributor.CreateKeyBindings(PrimaryModifierProfile.Windows))];

        return Task.Run(() => WorkbenchKeyBindings.CreateAsync(host.Host, declarations, path ?? host.KeyBindingsFile + ".unused", focus)).GetAwaiter().GetResult();
    }
}
