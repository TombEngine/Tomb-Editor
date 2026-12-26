using Nickelony.Toolkit.KeyBindings;
using System.ComponentModel;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Commands;

namespace TombLib.Workbench.Tests.Commands;

[TestClass]
public class ShortcutTextsTests
{
    private static readonly KeyChord s_f11 = new(new KeyStroke(KeyCode.F11, KeyModifiers.None));

    [TestMethod]
    public async Task Indexer_IsEmptyUntilTheKeyBindingsAreAttached_AndThenFollowsThem()
    {
        var kit = new KeyTestKit();
        var texts = new ShortcutTexts();
        var changed = new List<string?>();

        texts.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.AreEqual(string.Empty, texts["build.run"]);

        texts.Attach(await kit.CreateAsync());

        Assert.AreEqual("Item[]", changed.Single(), "Attaching refreshes every binding of the indexer.");
        Assert.AreEqual("F5", texts["build.run"]);
        Assert.AreEqual(string.Empty, texts["tab.back"], "A command with no key shows none.");
        Assert.AreEqual(string.Empty, texts["no.such.command"]);

        Assert.AreEqual(KeyBindingOutcome.Succeeded, await kit.Keys.Service.ApplyAsync("build.run", [s_f11], KeyBindingConflictPolicy.Reject));

        Assert.AreEqual("F11", texts["build.run"], "A rebinding shows at once.");
        Assert.IsTrue(changed.Count >= 2, "A rebinding refreshes the binding.");
    }

    [TestMethod]
    public async Task Attach_Again_FollowsTheNewKeyBindingsOnly()
    {
        var first = new KeyTestKit();
        var second = new KeyTestKit();
        var texts = new ShortcutTexts();
        int refreshes = 0;

        texts.PropertyChanged += (_, _) => refreshes++;
        texts.Attach(await first.CreateAsync());
        texts.Attach(await second.CreateAsync());

        refreshes = 0;

        Assert.AreEqual(KeyBindingOutcome.Succeeded, await first.Keys.Service.ApplyAsync("build.run", [s_f11], KeyBindingConflictPolicy.Reject));
        Assert.AreEqual(0, refreshes, "The first key bindings are not followed any more.");
        Assert.AreEqual("F5", texts["build.run"], "The text comes from the key bindings that were attached last.");

        Assert.AreEqual(KeyBindingOutcome.Succeeded, await second.Keys.Service.ApplyAsync("build.run", [s_f11], KeyBindingConflictPolicy.Reject));
        Assert.IsTrue(refreshes > 0, "The key bindings that were attached last are followed.");
        Assert.AreEqual("F11", texts["build.run"]);
    }

    [TestMethod]
    public void ItIsAPropertyChangeNotifier_ThatAViewCanBindTo()
        => Assert.IsInstanceOfType(new ShortcutTexts(), typeof(INotifyPropertyChanged));
}
