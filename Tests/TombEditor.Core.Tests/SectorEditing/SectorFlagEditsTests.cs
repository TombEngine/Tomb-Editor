using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The flag commands of the Sectors group: with the option to set the attributes at once, the area takes one state that the majority decides; without it, each sector toggles its own flag.
/// </summary>
[TestClass]
public sealed class SectorFlagEditsTests
{
    // Two by two sectors inside the border walls.
    private static readonly RectangleInt2 s_area = new(1, 1, 2, 2);

    [TestMethod]
    [DataRow(0, true)]
    [DataRow(1, true)]
    [DataRow(2, true)]
    [DataRow(3, false)]
    [DataRow(4, false)]
    public void AtOnceTheAreaIsSetWhileAtMostHalfOfItHasTheFlag_AndClearedOtherwise(int flagged, bool set)
    {
        Room room = CreateRoom(flagged);

        SectorFlagEdits.Toggle(room, s_area, SectorFlags.Box, probeThroughPortals: false, setAtOnce: true);

        foreach (Sector sector in SectorsOf(room))
            Assert.AreEqual(set, sector.HasFlag(SectorFlags.Box), $"{flagged} of 4 had the flag.");
    }

    [TestMethod]
    public void OneByOneEachSectorTogglesItsOwnFlag_AndTheOtherFlagsStay()
    {
        Room room = CreateRoom(1);

        foreach (Sector sector in SectorsOf(room))
            sector.Flags |= SectorFlags.Monkey;

        SectorFlagEdits.Toggle(room, s_area, SectorFlags.Box, probeThroughPortals: false, setAtOnce: false);

        Sector[] sectors = [.. SectorsOf(room)];

        Assert.IsFalse(sectors[0].HasFlag(SectorFlags.Box), "The flagged sector lost the flag.");
        Assert.IsTrue(sectors.Skip(1).All(static sector => sector.HasFlag(SectorFlags.Box)), "The others took it.");
        Assert.IsTrue(sectors.All(static sector => sector.HasFlag(SectorFlags.Monkey)));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SetGivesEverySectorTheSameState_WhateverItHad(bool isOn)
    {
        Room room = CreateRoom(3);

        foreach (Sector sector in SectorsOf(room))
            sector.Flags |= SectorFlags.Monkey;

        for (int i = 0; i < 2; i++)
            SectorFlagEdits.Set(room, s_area, SectorFlags.Box, isOn, probeThroughPortals: false);

        Assert.IsTrue(SectorsOf(room).All(sector => sector.HasFlag(SectorFlags.Box) == isOn));
        Assert.IsTrue(SectorsOf(room).All(static sector => sector.HasFlag(SectorFlags.Monkey)), "The other flags stay.");
    }

    [TestMethod]
    public void TheForcedSolidFloorTogglesOnTheAreaOnly()
    {
        Room room = CreateRoom(0);

        room.Sectors[1, 1].ForceFloorSolid = true;

        SectorFlagEdits.ToggleForceFloorSolid(room, new RectangleInt2(1, 1, 2, 1));

        Assert.IsFalse(room.Sectors[1, 1].ForceFloorSolid);
        Assert.IsTrue(room.Sectors[2, 1].ForceFloorSolid);
        Assert.IsFalse(room.Sectors[1, 2].ForceFloorSolid, "Outside the area.");
    }

    private static Room CreateRoom(int flagged)
    {
        var room = new Room(Level.CreateSimpleLevel(), 4, 4, Vector3.One);

        foreach (Sector sector in SectorsOf(room).Take(flagged))
            sector.Flags |= SectorFlags.Box;

        return room;
    }

    private static IEnumerable<Sector> SectorsOf(Room room)
    {
        for (int x = s_area.X0; x <= s_area.X1; x++)
        {
            for (int z = s_area.Y0; z <= s_area.Y1; z++)
                yield return room.Sectors[x, z];
        }
    }
}
