using Microsoft.Extensions.DependencyInjection;
using TombLib.Wad;
using WadTool.Selection;
using WadTool.Sessions;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Selection;

/// <summary>
/// The selection of the tree of an open wad: it belongs to the session of the wad, so each role has its own and a replaced wad starts with none, and only a report that changes it is
/// announced.
/// </summary>
[TestClass]
public sealed class WadTreeSelectionTests
{
    private static readonly IWadObjectId s_moveable = new WadMoveableId(35);
    private static readonly IWadObjectId s_static = new WadStaticId(5);

    [TestMethod]
    public void AReportThatChangesTheSelectionIsAnnounced_AndAnEqualReportIsNot()
    {
        using ServiceProvider services = CoreServices.Create();
        WadSession session = services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, new Wad2());
        var selection = WadTreeSelection.Of(session);
        List<TreeSelectionChangedMessage> changes = CoreServices.Record<TreeSelectionChangedMessage>(services);

        selection.Set([s_moveable, s_static]);
        selection.Set([new WadMoveableId(35), new WadStaticId(5)]);
        selection.Set([s_static, s_moveable]);
        selection.Set([]);

        CollectionAssert.AreEqual(new[] { s_static, s_moveable }, changes[1].Current.ToList(), "Another order is another selection: the first id is the one the commands take first.");
        Assert.AreEqual(3, changes.Count);
        Assert.IsTrue(changes.All(change => change.Session == session));
        CollectionAssert.AreEqual(changes[1].Current.ToList(), changes[2].Previous.ToList());
        Assert.AreEqual(0, selection.Objects.Count);
    }

    [TestMethod]
    public void EachRoleHasItsOwnSelection_AndAReplacedWadStartsWithNone()
    {
        using ServiceProvider services = CoreServices.Create();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        WadSession source = workspace.Open(WadArea.Source, new Wad2());
        WadSession destination = workspace.Open(WadArea.Destination, new Wad2());

        WadTreeSelection.Of(source).Set([s_moveable]);
        WadTreeSelection.Of(destination).Set([s_static]);

        WadSession replacement = workspace.Open(WadArea.Destination, new Wad2());

        Assert.AreEqual(0, WadTreeSelection.Of(replacement).Objects.Count);
        CollectionAssert.AreEqual(new[] { s_moveable }, WadTreeSelection.Of(source).Objects.ToList());
    }

    [TestMethod]
    public void TheSelectionOfARoleIsTheSelectionOfTheWadOpenInIt_AndNoneWhenTheRoleIsEmpty()
    {
        using ServiceProvider services = CoreServices.Create();
        var workspace = services.GetRequiredService<IWadWorkspace>();

        Assert.AreEqual(0, WadTreeSelection.ObjectsOf(workspace, WadArea.Destination).Count);

        WadSession destination = workspace.Open(WadArea.Destination, new Wad2());
        WadSession source = workspace.Open(WadArea.Source, new Wad2());

        WadTreeSelection.Of(destination).Set([s_moveable]);
        WadTreeSelection.Of(source).Set([s_static, s_moveable]);

        CollectionAssert.AreEqual(new[] { s_moveable }, WadTreeSelection.ObjectsOf(workspace, WadArea.Destination).ToList());
        CollectionAssert.AreEqual(new[] { s_static, s_moveable }, WadTreeSelection.ObjectsOf(workspace, WadArea.Source).ToList());

        workspace.Close(WadArea.Source);

        Assert.AreEqual(0, WadTreeSelection.ObjectsOf(workspace, WadArea.Source).Count, "The selection of a closed wad ended with its session.");
    }
}
