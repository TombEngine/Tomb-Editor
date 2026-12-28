using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TestSupport;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// What a tool for heights takes hold of when it is pressed on a face. The golden holds the answers for every face with every diagonal split of the floor and the ceiling, at the press and later,
/// because a drag can turn the split. A line gives the face that stands for the pressed one, its surface, and the splits of that surface with which it belongs to the step half.
/// </summary>
[TestClass]
public sealed class GrabbedFaceTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Core.Tests", "SectorEditing", "Goldens");
    private static readonly DiagonalSplit[] s_splits = Enum.GetValues<DiagonalSplit>();

    // A room of 7 by 7 sectors with a wall and a diagonal wall, which draw the middle of a wall on every side and along the diagonal.
    private static readonly VectorInt2 s_wall = new(2, 2);
    private static readonly VectorInt2 s_diagonalWall = new(4, 4);

    [TestMethod]
    public void EveryFaceStandsForTheSurfaceAndTheHalfThatTheGoldenSays()
    {
        CatalogSetup.EnsureLoaded();

        Room room = CreateRoom();

        Golden.Verify(s_goldenFolder, "GrabbedFaces", string.Join("\n", Enum.GetValues<SectorFace>().SelectMany(face => Describe(room, face))));
    }

    [TestMethod]
    public void TheMiddleOfAWallThatTheRoomDoesNotDrawIsRefused()
    {
        CatalogSetup.EnsureLoaded();

        Room room = CreateRoom();

        Assert.ThrowsException<InvalidOperationException>(() => new GrabbedFace(room, s_wall, SectorFace.Wall_Diagonal_Middle, 0.0f));
        Assert.ThrowsException<InvalidOperationException>(() => new GrabbedFace(room, new VectorInt2(3, 3), SectorFace.Wall_PositiveX_Middle, 0.0f));
    }

    private static IEnumerable<string> Describe(Room room, SectorFace face)
    {
        VectorInt2 position = face == SectorFace.Wall_Diagonal_Middle ? s_diagonalWall : s_wall;

        if (!face.IsMiddleWall())
            return DescribeSplits(room, position, face, 0.0f, face.ToString());

        float highest = room.GetFaceHighestPoint(position.X, position.Y, face);
        float lowest = room.GetFaceLowestPoint(position.X, position.Y, face);
        float center = (highest + lowest) / 2.0f;

        Assert.IsTrue(room.IsFaceDefined(position.X, position.Y, face) && highest - lowest > 2.0f, $"The room draws {face}.");

        return
        [
            .. DescribeSplits(room, position, face, center - 1.0f, face + " below its center"),
            .. DescribeSplits(room, position, face, center, face + " at its center"),
            .. DescribeSplits(room, position, face, center + 1.0f, face + " above its center")
        ];
    }

    // One line when the splits at the press do not matter, otherwise a line for each split of the surface that matters.
    private static IEnumerable<string> DescribeSplits(Room room, VectorInt2 position, SectorFace face, float height, string name)
    {
        string[][] byFloor = [.. s_splits.Select(floor => s_splits.Select(ceiling => DescribePress(room, position, face, height, floor, ceiling)).ToArray())];
        bool floorMatters = Enumerable.Range(0, s_splits.Length).Any(ceiling => byFloor.Any(row => row[ceiling] != byFloor[0][ceiling]));
        bool ceilingMatters = byFloor.Any(static row => row.Any(answer => answer != row[0]));

        Assert.IsFalse(floorMatters && ceilingMatters, $"{name}: the splits of both surfaces matter.");

        if (!floorMatters && !ceilingMatters)
            return [$"{name}: {byFloor[0][0]}"];

        return s_splits.Select((split, index) => $"{name}, pressed with the {(floorMatters ? "floor" : "ceiling")} split {split}: {(floorMatters ? byFloor[index][0] : byFloor[0][index])}");
    }

    private static string DescribePress(Room room, VectorInt2 position, SectorFace face, float height, DiagonalSplit floor, DiagonalSplit ceiling)
    {
        Sector sector = room.Sectors[position.X, position.Y];

        SetSplits(floor, ceiling);
        var grabbed = new GrabbedFace(room, position, face, height);
        var stepSplits = new List<DiagonalSplit>();

        foreach (DiagonalSplit split in s_splits)
        {
            bool[] answers = [.. s_splits.Select(other => IsOnStepHalf(split, other)).Distinct()];

            Assert.AreEqual(1, answers.Length, $"{face}: the split of the other surface matters.");

            if (answers[0])
                stepSplits.Add(split);
        }

        return $"{grabbed.Face} of the {(grabbed.BelongsToFloor ? "floor" : "ceiling")}, step half with {(stepSplits.Count == 0 ? "no split" : string.Join(' ', stepSplits))}";

        bool IsOnStepHalf(DiagonalSplit own, DiagonalSplit other)
        {
            SetSplits(grabbed.BelongsToFloor ? own : other, grabbed.BelongsToFloor ? other : own);

            return grabbed.IsOnStepHalf;
        }

        void SetSplits(DiagonalSplit floorSplit, DiagonalSplit ceilingSplit)
        {
            sector.Floor.DiagonalSplit = floorSplit;
            sector.Ceiling.DiagonalSplit = ceilingSplit;
        }
    }

    private static Room CreateRoom()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        Room room = new(level, 7, 7, level.Settings.DefaultAmbientLight);

        room.Sectors[s_wall.X, s_wall.Y].Type = SectorType.Wall;

        Sector diagonalWall = room.Sectors[s_diagonalWall.X, s_diagonalWall.Y];

        diagonalWall.Type = SectorType.Wall;
        diagonalWall.Floor.DiagonalSplit = DiagonalSplit.XnZp;
        diagonalWall.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
        room.BuildGeometry();

        return room;
    }
}
