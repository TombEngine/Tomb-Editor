using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Wad;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Selection;
using WadTool.Sessions;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// What the extensions learn about the selection in the lists of the open wads.
/// </summary>
[TestClass]
public sealed class SelectedWadObjectsTests
{
    [TestMethod]
    public void EachListTellsItsSelection_AndSeveralChangesAreOneNotice()
    {
        using ServiceProvider services = CoreServices.Create();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        var dispatcher = new QueueingDispatcher();
        using var selection = new SelectedWadObjects(workspace, services.GetRequiredService<IMessenger>(), new ExtensionNotices(new SilentMessages()), dispatcher);
        var heard = new List<string>();

        selection.Changed += notice =>
        {
            heard.Add($"{notice.Place.Id}: {selection.Get(notice.Place).Count}");

            return Task.CompletedTask;
        };

        WadSession destination = workspace.Open(WadArea.Destination, new Wad2());
        WadSession source = workspace.Open(WadArea.Source, new Wad2());
        dispatcher.RunPosted();
        heard.Clear();

        WadTreeSelection.Of(destination).Set([new WadStaticId(5)]);
        WadTreeSelection.Of(destination).Set([new WadMoveableId(7), new WadStaticId(5)]);
        Assert.AreEqual(0, heard.Count);
        dispatcher.RunPosted();
        AssertHeard("destination: 2");
        CollectionAssert.AreEqual(new[] { new WadSlot(WadObjectKind.Moveable, 7), new WadSlot(WadObjectKind.Static, 5) }, selection.Get(WadPlace.Destination).ToArray());
        Assert.AreEqual(0, selection.Get(WadPlace.Source).Count);

        WadTreeSelection.Of(source).Set([new WadSpriteSequenceId(463)]);
        dispatcher.RunPosted();
        AssertHeard("source: 1");

        workspace.Close(WadArea.Destination);
        dispatcher.RunPosted();
        AssertHeard("destination: 0");

        void AssertHeard(string expected)
        {
            Assert.AreEqual(expected, string.Join(", ", heard));
            heard.Clear();
        }
    }

    [TestMethod]
    public void AnExtensionSelectsObjects_InTheOrderOfTheListAndTheFirstIsShown()
    {
        using ServiceProvider services = CoreServices.Create();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        using var selection = new SelectedWadObjects(workspace, services.GetRequiredService<IMessenger>(), new ExtensionNotices(new SilentMessages()));
        var wad = new Wad2();
        int notices = 0;

        wad.Add(new WadStaticId(5), new WadStatic(new WadStaticId(5)));
        wad.Add(new WadStaticId(6), new WadStatic(new WadStaticId(6)));
        wad.Add(new WadMoveableId(7), new WadMoveable(new WadMoveableId(7)));
        workspace.Open(WadArea.Destination, wad);

        selection.Changed += _ =>
        {
            notices++;

            return Task.CompletedTask;
        };

        WadSlot moveable = new(WadObjectKind.Moveable, 7);
        WadSlot firstStatic = new(WadObjectKind.Static, 5);

        selection.Select(WadPlace.Destination, [firstStatic, moveable, firstStatic]);
        CollectionAssert.AreEqual(new[] { moveable, firstStatic }, selection.Get(WadPlace.Destination).ToArray());
        Assert.AreEqual(new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(7) }, workspace.MainSelection);
        Assert.AreEqual(1, notices);

        Assert.ThrowsException<ArgumentException>(() => selection.Select(WadPlace.Destination, [new WadSlot(WadObjectKind.Static, 6), new WadSlot(WadObjectKind.Static, 40)]));
        Assert.ThrowsException<ArgumentException>(() => selection.Select(WadPlace.Destination, [new WadSlot((WadObjectKind)9, 6)]));
        Assert.ThrowsException<InvalidOperationException>(() => selection.Select(WadPlace.Source, []));
        Assert.AreEqual(2, selection.Get(WadPlace.Destination).Count, "What cannot be selected leaves the selection.");

        selection.Select(WadPlace.Destination, []);
        Assert.AreEqual(0, selection.Get(WadPlace.Destination).Count);
        Assert.AreEqual(2, notices);
    }

    private sealed class SilentMessages : IExtensionMessages
    {
        public void Show(string text, MessageKind kind = MessageKind.Information)
        { }
    }
}
