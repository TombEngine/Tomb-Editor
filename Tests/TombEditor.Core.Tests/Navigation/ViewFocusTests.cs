using System.Numerics;
using TombEditor.Navigation;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Navigation;

/// <summary>Where the camera of the editor looks to show a room: its middle, in world units with the position of the room added, from a distance that grows with its size.</summary>
[TestClass]
public sealed class ViewFocusTests
{
    [TestMethod]
    public void ARoomIsLookedAtInItsMiddle_FromFartherAwayTheLargerItIs()
    {
        var level = Level.CreateSimpleLevel();
        var room = new Room(level, 10, 10, Vector3.One) { Position = new VectorInt3(2, 512, 3) };
        ViewFocus focus = ViewFocus.OfRoom(room);

        Assert.AreEqual(new Vector3(2048.0f, 512.0f, 3072.0f) + room.GetLocalCenter(), focus.Target);
        Assert.AreEqual(ViewFocus.DistanceFor(10, 10), focus.Distance);
        Assert.AreEqual(2.1f * Level.SectorSizeUnit, ViewFocus.DistanceFor(0, 0));
        Assert.IsTrue(ViewFocus.DistanceFor(3, 1) < focus.Distance, "Fewer sectors are shown from closer.");
    }
}
