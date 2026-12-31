using System.Numerics;
using TombEditor.Rooms;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Tests;

/// <summary>
/// Editor operations that copy or move whole sectors carry the step halves of split floors and ceilings with the rest of the sector: a copy of sectors
/// pastes them back as they were, and a merge of rooms at different heights moves them with their main halves into the height frame of the merged room.
/// The copy needs no editor and runs anywhere; the merge goes through the editor, which needs Windows.
/// </summary>
[TestClass]
[DoNotParallelize]
public class StepHalfCarryTests
{
    private const int Click = Level.FullClickHeight;

    [TestMethod]
    public void CopiedSectorsPasteWithTheirStepHalves()
    {
        var room = new Room(new Level(), 6, 6, Vector3.Zero);
        Sector split = room.Sectors[3, 4];
        Sector plain = room.Sectors[4, 4];
        DetachStepHalves(split);
        split.SetFaceTexture(SectorFace.Wall_Diagonal_QA_Reverse, TextureArea.Invisible);
        split.SetFaceTexture(SectorFace.Wall_Diagonal_WS_Reverse, TextureArea.Invisible);

        Sector[,] pasted = new SectorsClipboardData(room, new RectangleInt2(3, 4, 4, 4)).GetSectors([]);

        Assert.IsTrue(pasted[0, 0].Floor.StepHalfDetached && pasted[0, 0].Ceiling.StepHalfDetached);
        Assert.AreEqual(split.Floor.GetStepDiagonal(), pasted[0, 0].Floor.GetStepDiagonal());
        Assert.AreEqual(split.Ceiling.GetStepDiagonal(), pasted[0, 0].Ceiling.GetStepDiagonal());
        Assert.AreEqual(split.Floor, pasted[0, 0].Floor, "The floor, its split and its corners come back as they were.");
        Assert.AreEqual(split.Ceiling, pasted[0, 0].Ceiling);
        Assert.IsTrue(pasted[0, 0].GetFaceTexture(SectorFace.Wall_Diagonal_QA_Reverse).TextureIsInvisible, "The faces past a crossing keep their textures.");
        Assert.IsTrue(pasted[0, 0].GetFaceTexture(SectorFace.Wall_Diagonal_WS_Reverse).TextureIsInvisible);
        Assert.AreEqual(plain.Floor, pasted[1, 0].Floor, "A sector without a split comes back without a step half.");
        Assert.AreEqual(plain.Ceiling, pasted[1, 0].Ceiling);
    }

    [TestMethod]
    public void CopiedSectorsAndRoomsKeepAFlatStepHalfPastTheMainHalfAndItsSplits()
    {
        var level = new Level();
        var room = new Room(level, 6, 6, Vector3.Zero);
        level.AssignRoomToFree(room);

        foreach (Sector sector in room.Sectors)
            sector.Floor.SetHeight(4 * Click);

        // The corner of the main half at the lower X is lowered past the flat step half. The split cuts only the wall between the halves: the sectors around it are as high as the main half.
        Sector step = room.Sectors[3, 3];
        step.Floor.DiagonalSplit = DiagonalSplit.XnZn;
        step.Floor.SetHeight(DiagonalSplit.XnZn.GetApex(), 0);
        step.Floor.SetHeight(DiagonalSplit.XnZn.GetDiagonalCorners().AtLowXEnd, -3 * Click);
        step.ExtraFloorSplits.Add(new SectorSplit(2 * Click));
        step.FixHeights();
        room.BuildGeometry();

        Assert.IsTrue(step.Floor.HasReverseWall(isFloor: true));

        Sector[,] sectors = new SectorsClipboardData(room, new RectangleInt2(3, 3, 3, 3)).GetSectors([]);
        Level copied = new RoomClipboardData(level, [room]).CreateLevel();

        foreach (Sector copy in new[] { sectors[0, 0], copied.ExistingRooms.Single(copy => copy.NumXSectors == room.NumXSectors).Sectors[3, 3] })
        {
            Assert.AreEqual(step.Floor, copy.Floor);
            Assert.AreEqual(1, copy.ExtraFloorSplits.Count);

            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
                Assert.AreEqual(step.ExtraFloorSplits[0].GetEdge(corner), copy.ExtraFloorSplits[0].GetEdge(corner));
        }
    }

    [TestMethod]
    public void MergingRoomsAtDifferentHeightsMovesTheStepHalvesWithTheirSectors()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        Room raised = scenario.Room2;
        raised.Position += new VectorInt3(0, 2 * Click, 0);

        Sector sector = raised.Sectors[5, 5];
        DetachStepHalves(sector);
        SectorSurface floor = sector.Floor;
        SectorSurface ceiling = sector.Ceiling;
        VectorInt2 sectorInWorld = raised.SectorPos + new VectorInt2(5, 5);

        Room merged = scenario.Workspace.Get<RoomMerging>().Merge([scenario.Room1, raised], _ => true, (_, _) => true) ?? throw new AssertFailedException("The rooms were not merged.");

        Sector moved = merged.GetSector(sectorInWorld - merged.SectorPos);
        int shift = raised.Position.Y - merged.Position.Y;
        Assert.AreNotEqual(0, shift, "The rooms are at different heights.");

        foreach (SurfaceHalf half in new[] { SurfaceHalf.Main, SurfaceHalf.Step })
        {
            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            {
                Assert.AreEqual(floor.GetHeight(corner, half) + shift, moved.Floor.GetHeight(corner, half), $"The floor's {half} half at {corner}.");
                Assert.AreEqual(ceiling.GetHeight(corner, half) + shift, moved.Ceiling.GetHeight(corner, half), $"The ceiling's {half} half at {corner}.");
            }
        }

        Assert.IsTrue(moved.Floor.StepHalfDetached && moved.Ceiling.StepHalfDetached);
    }

    // A floor step that drops away from its main half and a ceiling step that rises from it, so that fixing the heights leaves both as they are.
    private static void DetachStepHalves(Sector sector)
    {
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZn;
        sector.Floor.SetStepDiagonal(sector.Floor.Min - Click, sector.Floor.Min - 3 * Click);

        sector.Ceiling.DiagonalSplit = DiagonalSplit.XpZp;
        sector.Ceiling.SetStepDiagonal(sector.Ceiling.Max + Click, sector.Ceiling.Max + 2 * Click);
    }
}
