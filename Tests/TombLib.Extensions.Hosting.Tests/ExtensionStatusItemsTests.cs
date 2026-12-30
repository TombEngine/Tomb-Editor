using TestSupport;
using WadTool.Tests.Infrastructure;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The items that the extensions show in the status bar: which ones, in which order, when the bar hears of a change, and which ones the user has hidden.
/// </summary>
[TestClass]
public sealed class ExtensionStatusItemsTests
{
    private const string ShowsText = """
        public sealed class Entry : IExtension
        {
            public Entry(IExtensionStatusBar statusBar) => statusBar.Show(new StatusItem("Text of ORDER") { Order = ORDER });

            public void Register(IExtensionRegistration registration) { }
        }
        """;

    [TestMethod]
    public async Task TheItemsStandByTheirNumber_AndThenByTheIdOfTheirExtension()
    {
        using var rig = new ExtensionRig();

        rig.Extensions.Add("B", ShowsText.Replace("ORDER", "0"), "test.b");
        rig.Extensions.Add("A", ShowsText.Replace("ORDER", "0"), "Test.A");
        rig.Extensions.Add("C", ShowsText.Replace("ORDER", "5"), "Test.C");
        rig.Extensions.Add("D", ShowsText.Replace("ORDER", "-5"), "Test.D");
        await rig.StartAsync("test.b", "Test.A", "Test.C", "Test.D");

        CollectionAssert.AreEqual(new[] { "Test.C", "Test.A", "test.b", "Test.D" }, rig.Get<ExtensionStatusItems>().All.Select(static item => item.Id).ToArray());
    }

    [TestMethod]
    public async Task AnExtensionThatDoesNotStartHasNoItem()
    {
        using var rig = new ExtensionRig();

        rig.Extensions.Add("Good", ShowsText.Replace("ORDER", "0"), "Test.Good");
        rig.Extensions.Add("Bad", ShowsText.Replace("ORDER", "0").Replace("registration) { }", "registration) => throw new InvalidOperationException();"), "Test.Bad");
        await rig.StartAsync("Test.Good", "Test.Bad");

        Assert.AreEqual("Test.Good", rig.Get<ExtensionStatusItems>().All.Single().Id);
    }

    [TestMethod]
    public async Task AnItemTakesThePlaceOfTheOneBefore_UntilTheExtensionHidesIt()
    {
        using var rig = await StartOneAsync();
        ExtensionStatusItems items = rig.Get<ExtensionStatusItems>();
        IExtensionStatusBar bar = items.For(rig.Host.Running[0].Manifest);

        Assert.IsFalse(items.HasItem("Test.One"));

        bar.Show(new StatusItem("First"));
        bar.Show(new StatusItem("Second") { State = StatusItemState.Warning });
        Assert.AreEqual(new StatusItem("Second") { State = StatusItemState.Warning }, items.All.Single().Item);
        Assert.ThrowsException<ArgumentException>(() => bar.Show(new StatusItem(" ")));

        bar.Hide();
        Assert.AreEqual(0, items.All.Count);
        Assert.IsTrue(items.HasItem("test.one"), "The user can still choose about an item that comes and goes.");
    }

    [TestMethod]
    public async Task TheBarHearsOnceOfManyChangesFromManyThreads_AndNotOfTheSameItemAgain()
    {
        using var rig = await StartOneAsync();
        var dispatcher = new QueueingDispatcher();
        var items = new ExtensionStatusItems(rig.Host, rig.Settings, dispatcher);
        IExtensionStatusBar bar = items.For(rig.Host.Running[0].Manifest);
        var heard = new List<string>();

        items.Changed += () => heard.AddRange(items.All.Select(static item => item.Item.Text));

        Parallel.For(0, 200, number => bar.Show(new StatusItem($"Number {number}")));
        bar.Show(new StatusItem("Last"));
        Assert.AreEqual(0, heard.Count, "The extension does not wait for the bar.");

        dispatcher.RunPosted();
        CollectionAssert.AreEqual(new[] { "Last" }, heard);

        bar.Show(new StatusItem("Last"));
        dispatcher.RunPosted();
        Assert.AreEqual(1, heard.Count);

        bar.Show(new StatusItem("Another"));
        dispatcher.RunPosted();
        CollectionAssert.AreEqual(new[] { "Last", "Another" }, heard);
    }

    [TestMethod]
    public async Task TheUserHidesAnItemAndShowsItAgain_WhateverTheExtensionDoes()
    {
        using var rig = await StartOneAsync();
        ExtensionStatusItems items = rig.Get<ExtensionStatusItems>();
        IExtensionStatusBar bar = items.For(rig.Host.Running[0].Manifest);
        int changes = 0;

        await rig.Settings.SetHiddenStatusItemsAsync(["Test.Absent"]);
        items.Changed += () => changes++;
        bar.Show(new StatusItem("Text"));
        await items.SetHiddenAsync("test.one", true);
        await items.SetHiddenAsync("Test.One", true);

        Assert.IsTrue(items.IsHidden("Test.One"));
        Assert.AreEqual(3, changes);
        CollectionAssert.AreEqual(new[] { "Test.Absent", "Test.One" }, rig.Settings.HiddenStatusItems.ToArray());

        bar.Show(new StatusItem("Other"));
        Assert.IsTrue(items.IsHidden("Test.One"));
        Assert.AreEqual("Other", items.All.Single().Item.Text, "The menu of the bar names the hidden ones too.");

        await items.SetHiddenAsync("TEST.ONE", false);
        CollectionAssert.AreEqual(new[] { "Test.Absent" }, rig.Settings.HiddenStatusItems.ToArray());
    }

    private static async Task<ExtensionRig> StartOneAsync()
    {
        var rig = new ExtensionRig();

        rig.Extensions.Add("One", ExtensionFolder.OneCommand);
        await rig.StartAsync("Test.One");

        return rig;
    }
}
