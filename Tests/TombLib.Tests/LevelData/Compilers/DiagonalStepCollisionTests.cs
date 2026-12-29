using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorCollision;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The collision the compilers write for a floor or ceiling matches the triangles the editor draws. The step half of a diagonal step (the floor in
/// front of a diagonal wall) is drawn flat at the height of its apex, so its collision is flat too, also when the other half slopes along the diagonal;
/// a detached step half is drawn and collides at its own heights. TombEngine stores a plane per triangle and writes both halves exactly. The classic
/// triangle encoding shares the corner values of the two triangles, so it has one step for both ends of the diagonal: on a diagonal wall it writes the
/// walkable half exactly; a step that differs between the two ends keeps its main half exact and warns. TR1 and TR2 write one quad per surface: on a
/// diagonal wall it is the walkable half or, for some shapes, a slope through the corners of the solid one, which the level check for bent floors
/// finds. A detached step half elsewhere warns.
/// </summary>
[TestClass]
public class DiagonalStepCollisionTests
{
    private const int Click = 256;
    private const int X = 2;
    private const int Z = 2;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZn, DiagonalSplit.XnZp, DiagonalSplit.XpZn, DiagonalSplit.XpZp];

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR2)]
    public void TheFloorInFrontOfADiagonalWallIsFlatWhenTheWallSubdivisionIsTilted(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            // The wall half's corner on one end of the diagonal is two clicks lower than the floor; the floor in front of the wall is flat at 0.
            var (floor, ceiling) = (new Corners(0, 0, 0, 0), new Corners(12, 12, 12, 12));
            floor = floor.With(DiagonalEnd(split, first: true), -2);
            ceiling = ceiling.With(DiagonalEnd(split, first: false), 14);

            Room room = BuildRoom(game, builder => builder
                .DiagonalWall(X, Z, split)
                .FloorCorners(X, Z, floor.XnZp * Click, floor.XpZp * Click, floor.XpZn * Click, floor.XnZn * Click, split)
                .CeilingCorners(X, Z, ceiling.XnZp * Click, ceiling.XpZp * Click, ceiling.XpZn * Click, ceiling.XnZn * Click, split));

            var warnings = AssertCollisionMatchesRender(game, room, mainHalfOnly: false, $"{split}");
            Assert.AreEqual(0, warnings.Count, $"{split}: {string.Join(" ", warnings)}");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    public void ADiagonalStepOnASectorThatSlopesAlongTheDiagonal(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            // The main half rises from 2 to 4 clicks along the diagonal; the step half is flat at its apex, at 0. On the ceiling the main half falls
            // from 10 to 8 clicks and the step half is flat at 12.
            var floor = new Corners(2, 2, 2, 2).With(DiagonalEnd(split, first: true), 4).With(Apex(split), 0);
            var ceiling = new Corners(10, 10, 10, 10).With(DiagonalEnd(split, first: true), 8).With(Apex(split), 12);

            Room room = BuildRoom(game, builder => builder
                .FloorCorners(X, Z, floor.XnZp * Click, floor.XpZp * Click, floor.XpZn * Click, floor.XnZn * Click, split)
                .CeilingCorners(X, Z, ceiling.XnZp * Click, ceiling.XpZp * Click, ceiling.XpZn * Click, ceiling.XnZn * Click, split));

            if (game == TRVersion.Game.TombEngine)
            {
                var warnings = AssertCollisionMatchesRender(game, room, mainHalfOnly: false, $"{split}");
                Assert.AreEqual(0, warnings.Count, $"{split}: {string.Join(" ", warnings)}");
            }
            else
            {
                var warnings = AssertCollisionMatchesRender(game, room, mainHalfOnly: true, $"{split}");
                Assert.AreEqual(2, warnings.Count, $"{split}: one warning for the floor and one for the ceiling.");
                StringAssert.Contains(warnings[0], $"Diagonal floor step in room '{room}' at {new VectorInt2(X, Z)}");
                StringAssert.Contains(warnings[1], $"Diagonal ceiling step in room '{room}' at {new VectorInt2(X, Z)}");
            }
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    public void ADiagonalStepOnALevelDiagonalMatchesTheRender(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            // The main half is flat at 3 clicks and the step half at 1 click; the ceiling halves are at 9 and 11 clicks.
            var floor = new Corners(3, 3, 3, 3).With(Apex(split), 1);
            var ceiling = new Corners(9, 9, 9, 9).With(Apex(split), 11);

            Room room = BuildRoom(game, builder => builder
                .FloorCorners(X, Z, floor.XnZp * Click, floor.XpZp * Click, floor.XpZn * Click, floor.XnZn * Click, split)
                .CeilingCorners(X, Z, ceiling.XnZp * Click, ceiling.XpZp * Click, ceiling.XpZn * Click, ceiling.XnZn * Click, split));

            var warnings = AssertCollisionMatchesRender(game, room, mainHalfOnly: false, $"{split}");
            Assert.AreEqual(0, warnings.Count, $"{split}: {string.Join(" ", warnings)}");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    public void SurfacesWithoutADiagonalStepMatchTheRender(TRVersion.Game game)
    {
        // A diagonal split with level halves, a quad slope, and a surface folded along each diagonal.
        (Corners Floor, DiagonalSplit Split, bool Toggled)[] shapes =
        [
            (new Corners(2, 2, 2, 2), DiagonalSplit.XpZn, false),
            (new Corners(2, 4, 4, 2), DiagonalSplit.None, false),
            (new Corners(0, 3, 1, 0), DiagonalSplit.None, false),
            (new Corners(0, 3, 1, 0), DiagonalSplit.None, true)
        ];

        foreach (var (floor, split, toggled) in shapes)
        {
            Room room = BuildRoom(game, builder => builder
                .FloorCorners(X, Z, floor.XnZp * Click, floor.XpZp * Click, floor.XpZn * Click, floor.XnZn * Click, split, toggled));

            var warnings = AssertCollisionMatchesRender(game, room, mainHalfOnly: false, $"{floor} {split} {toggled}");
            Assert.AreEqual(0, warnings.Count, string.Join(" ", warnings));
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    public void ADetachedStepHalfWithTheSameStepAtBothEndsMatchesTheRender(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            // The main half rises from 2 to 3 clicks along the diagonal and the step half is one click lower at both ends, with its apex at 0. On the
            // ceiling the main half falls from 10 to 9 clicks and the step half is one click higher, with its apex at 12.
            var floor = new Corners(2, 2, 2, 2).With(DiagonalEnd(split, first: true), 3).With(Apex(split), 0);
            var ceiling = new Corners(10, 10, 10, 10).With(DiagonalEnd(split, first: true), 9).With(Apex(split), 12);

            Room room = BuildRoom(game, builder => builder
                .FloorCorners(X, Z, floor.XnZp * Click, floor.XpZp * Click, floor.XpZn * Click, floor.XnZn * Click, split)
                .CeilingCorners(X, Z, ceiling.XnZp * Click, ceiling.XpZp * Click, ceiling.XpZn * Click, ceiling.XnZn * Click, split));

            DetachStepHalf(room, isCeiling: false, riseAtLowXEnd: -1, riseAtHighXEnd: -1);
            DetachStepHalf(room, isCeiling: true, riseAtLowXEnd: 1, riseAtHighXEnd: 1);

            var warnings = AssertCollisionMatchesRender(game, room, mainHalfOnly: false, $"{split}");
            Assert.AreEqual(0, warnings.Count, $"{split}: {string.Join(" ", warnings)}");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    public void ATwistedStepHalfIsExactInTombEngineAndTakesTheAverageStepInTheClassicEngines(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            // The main half is flat at 3 clicks; the step half is one click lower at the end of the lower X and two at the other, with its apex at 1.
            // The ceiling mirrors it: main half at 9, the step half one and two clicks higher, apex at 11.
            var floor = new Corners(3, 3, 3, 3).With(Apex(split), 1);
            var ceiling = new Corners(9, 9, 9, 9).With(Apex(split), 11);

            Room room = BuildRoom(game, builder => builder
                .FloorCorners(X, Z, floor.XnZp * Click, floor.XpZp * Click, floor.XpZn * Click, floor.XnZn * Click, split)
                .CeilingCorners(X, Z, ceiling.XnZp * Click, ceiling.XpZp * Click, ceiling.XpZn * Click, ceiling.XnZn * Click, split));

            DetachStepHalf(room, isCeiling: false, riseAtLowXEnd: -1, riseAtHighXEnd: -2);
            DetachStepHalf(room, isCeiling: true, riseAtLowXEnd: 1, riseAtHighXEnd: 2);

            if (game == TRVersion.Game.TombEngine)
            {
                var warnings = AssertCollisionMatchesRender(game, room, mainHalfOnly: false, $"{split}");
                Assert.AreEqual(0, warnings.Count, $"{split}: {string.Join(" ", warnings)}");
                continue;
            }

            var classicWarnings = AssertCollisionMatchesRender(game, room, mainHalfOnly: true, $"{split}");
            Assert.AreEqual(2, classicWarnings.Count, $"{split}: one warning for the floor and one for the ceiling.");
            StringAssert.Contains(classicWarnings[0], $"Diagonal floor step in room '{room}' at {new VectorInt2(X, Z)}");
            StringAssert.Contains(classicWarnings[0], "average step");
            StringAssert.Contains(classicWarnings[1], $"Diagonal ceiling step in room '{room}' at {new VectorInt2(X, Z)}");

            // The average of a step of one and two clicks, rounded away from zero, is two clicks: the step half is written flat at 1 and 11 clicks, the
            // height of its apex.
            AssertStepHalfCollision(game, room, isCeiling: false, 1, $"{split}");
            AssertStepHalfCollision(game, room, isCeiling: true, 11, $"{split}");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR2)]
    public void TheTiltedDetachedFloorInFrontOfADiagonalWallMatchesTheRender(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            // The wall's subdivisions are at 2 and 10 clicks. The floor in front of the wall is two clicks lower at the end of the lower X and one at the
            // other, with its apex at 0, so it rises toward the higher X; the ceiling is tilted the other way.
            var floor = new Corners(2, 2, 2, 2).With(Apex(split), 0);
            var ceiling = new Corners(10, 10, 10, 10).With(Apex(split), 12);

            Room room = BuildRoom(game, builder => builder
                .DiagonalWall(X, Z, split)
                .FloorCorners(X, Z, floor.XnZp * Click, floor.XpZp * Click, floor.XpZn * Click, floor.XnZn * Click, split)
                .CeilingCorners(X, Z, ceiling.XnZp * Click, ceiling.XpZp * Click, ceiling.XpZn * Click, ceiling.XnZn * Click, split));

            DetachStepHalf(room, isCeiling: false, riseAtLowXEnd: -2, riseAtHighXEnd: -1);
            DetachStepHalf(room, isCeiling: true, riseAtLowXEnd: 2, riseAtHighXEnd: 1);

            var warnings = AssertCollisionMatchesRender(game, room, mainHalfOnly: false, $"{split}");
            Assert.AreEqual(0, warnings.Count, $"{split}: {string.Join(" ", warnings)}");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR2)]
    public void AGhostBlockOnADiagonalWallMovesTheFloorAndTheCeilingInFrontOfIt(TRVersion.Game game)
    {
        // The offsets in clicks at the two ends of the diagonal and at the apex.
        (int First, int Second, int Apex)[] offsets = [(1, 1, 1), (0, 0, 2), (3, 3, 0), (0, 2, 1), (-1, -3, 0)];

        foreach (DiagonalSplit split in s_splits)
        {
            foreach ((int first, int second, int apex) in offsets)
            {
                foreach (bool detached in new[] { false, true })
                {
                    var floor = new Corners(2, 2, 2, 2).With(Apex(split), 0);
                    var ceiling = new Corners(10, 10, 10, 10).With(Apex(split), 12);

                    // The offset in the solid half has no effect.
                    var ghostBlock = new Corners(9, 9, 9, 9).With(DiagonalEnd(split, first: true), first).With(DiagonalEnd(split, first: false), second).With(Apex(split), apex);

                    Room room = BuildRoom(game, builder => builder
                        .DiagonalWall(X, Z, split)
                        .FloorCorners(X, Z, floor.XnZp * Click, floor.XpZp * Click, floor.XpZn * Click, floor.XnZn * Click, split)
                        .CeilingCorners(X, Z, ceiling.XnZp * Click, ceiling.XpZp * Click, ceiling.XpZn * Click, ceiling.XnZn * Click, split)
                        .GhostBlock(X, Z, ghostBlock.ToSurface(Click), ghostBlock.ToSurface(-Click)));

                    if (detached)
                    {
                        DetachStepHalf(room, isCeiling: false, riseAtLowXEnd: -2, riseAtHighXEnd: -1);
                        DetachStepHalf(room, isCeiling: true, riseAtLowXEnd: 2, riseAtHighXEnd: 1);
                    }

                    string message = $"{split} {ghostBlock} detached {detached}";
                    var warnings = AssertCollisionMatchesRender(game, room, mainHalfOnly: false, message);
                    Assert.AreEqual(0, warnings.Count, $"{message}: {string.Join(" ", warnings)}");
                }
            }
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR2)]
    public void AStepWhoseHalvesCrossKeepsTheHeightsTheEngineCanWriteAndHasAWarningOfItsOwn(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            // The main halves are flat at 3 and 9 clicks; the step half is two clicks on its own side at the end of the lower X and one past the main half at the other.
            var floor = new Corners(3, 3, 3, 3).With(Apex(split), 1);
            var ceiling = new Corners(9, 9, 9, 9).With(Apex(split), 11);

            Room room = BuildRoom(game, builder => builder
                .FloorCorners(X, Z, floor.XnZp * Click, floor.XpZp * Click, floor.XpZn * Click, floor.XnZn * Click, split)
                .CeilingCorners(X, Z, ceiling.XnZp * Click, ceiling.XpZp * Click, ceiling.XpZn * Click, ceiling.XnZn * Click, split));

            DetachStepHalf(room, isCeiling: false, riseAtLowXEnd: -2, riseAtHighXEnd: 1);
            DetachStepHalf(room, isCeiling: true, riseAtLowXEnd: 2, riseAtHighXEnd: -1);

            // One slope for the whole surface has the heights of neither half.
            if (game != TRVersion.Game.TR2)
                AssertCollisionMatchesRender(game, room, mainHalfOnly: game == TRVersion.Game.TR4, $"{split}");

            if (game == TRVersion.Game.TombEngine)
                continue; // Its warnings come from the compilation of a level.

            foreach (bool isCeiling in new[] { false, true })
            {
                var warnings = CompiledSurface(game, room, isCeiling).Warnings;
                Assert.AreEqual(1, warnings.Count, $"{split}: {string.Join(" ", warnings)}");
                StringAssert.Contains(warnings[0],
                    $"Diagonal {(isCeiling ? "ceiling" : "floor")} step in room '{room}' at {new VectorInt2(X, Z)} has two halves that cross");
            }
        }
    }

    [TestMethod]
    public void TR2WarnsThatItCannotWriteADetachedStepHalf()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            var floor = new Corners(3, 3, 3, 3).With(Apex(split), 1);

            Room room = BuildRoom(TRVersion.Game.TR2, builder => builder
                .FloorCorners(X, Z, floor.XnZp * Click, floor.XpZp * Click, floor.XpZn * Click, floor.XnZn * Click, split));

            Assert.AreEqual(0, CompiledSurface(TRVersion.Game.TR2, room, isCeiling: false).Warnings.Count, $"{split}: a flat step has no warning.");

            DetachStepHalf(room, isCeiling: false, riseAtLowXEnd: -1, riseAtHighXEnd: -2);
            var warnings = CompiledSurface(TRVersion.Game.TR2, room, isCeiling: false).Warnings;

            Assert.AreEqual(1, warnings.Count, $"{split}: {string.Join(" ", warnings)}");
            StringAssert.Contains(warnings[0], $"Diagonal floor step in room '{room}' at {new VectorInt2(X, Z)} has a step half with heights of its own");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR2)]
    public void AStepHalfDetachedAtTheHeightOfItsApexCompilesAsTheFlatStep(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool wall in new[] { false, true })
            {
                // The main half slopes along the diagonal, which the classic engines approximate, and on a wall write as the walkable half.
                var floor = new Corners(2, 2, 2, 2).With(DiagonalEnd(split, first: true), 4).With(Apex(split), 0);
                var ceiling = new Corners(10, 10, 10, 10).With(DiagonalEnd(split, first: true), 8).With(Apex(split), 12);

                Room room = BuildRoom(game, builder =>
                {
                    builder.FloorCorners(X, Z, floor.XnZp * Click, floor.XpZp * Click, floor.XpZn * Click, floor.XnZn * Click, split)
                        .CeilingCorners(X, Z, ceiling.XnZp * Click, ceiling.XpZp * Click, ceiling.XpZn * Click, ceiling.XnZn * Click, split);

                    if (wall)
                        builder.DiagonalWall(X, Z, split);
                });

                string flatFloor = CompiledSurfaceText(game, room, isCeiling: false);
                string flatCeiling = CompiledSurfaceText(game, room, isCeiling: true);
                Sector sector = room.Sectors[X, Z];
                sector.Floor.SetHeight(DiagonalEnd(split, first: true), SurfaceHalf.Step, 0);
                sector.Ceiling.SetHeight(DiagonalEnd(split, first: true), SurfaceHalf.Step, 12 * Click);

                Assert.IsTrue(sector.Floor.StepHalfDetached && sector.Ceiling.StepHalfDetached);
                Assert.AreEqual(flatFloor, CompiledSurfaceText(game, room, isCeiling: false), $"{split} wall {wall}: floor");
                Assert.AreEqual(flatCeiling, CompiledSurfaceText(game, room, isCeiling: true), $"{split} wall {wall}: ceiling");
            }
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR2)]
    public void TheLevelCheckFindsTheStepsThatTheBuildWarnsAbout(TRVersion.Game game)
    {
        var kinds = new HashSet<DiagonalStepIssue>();

        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool isCeiling in new[] { false, true })
            {
                Room room = BuildRoom(game, builder => builder.FloorCorners(X, Z, 0, 0, 0, 0, split).CeilingCorners(X, Z, 12 * Click, 12 * Click, 12 * Click, 12 * Click, split));

                foreach (int[] heights in Heights())
                    AssertAgree(room, split, isCeiling, heights);
            }
        }

        DiagonalStepIssue[] expected = game == TRVersion.Game.TR2
            ? [DiagonalStepIssue.None, DiagonalStepIssue.OneSlopeStep, DiagonalStepIssue.Crossing]
            : [DiagonalStepIssue.None, DiagonalStepIssue.Uneven, DiagonalStepIssue.Crossing];
        CollectionAssert.AreEquivalent(expected, kinds.ToArray());

        // The main half at its own corner and at the two ends, and the apex; then the two ends of the step half when it has heights of its own.
        static IEnumerable<int[]> Heights()
        {
            for (int shape = 0; shape < 3 * 3 * 3 * 3; shape++)
            {
                int[] flat = [5 + (shape % 3), 5 + (shape / 3 % 3), 5 + (shape / 9 % 3), 5 + (shape / 27)];
                yield return flat;

                for (int step = 0; step < 9; step++)
                    yield return [.. flat, 5 + (step % 3), 5 + (step / 3)];
            }
        }

        void AssertAgree(Room room, DiagonalSplit split, bool isCeiling, int[] heights)
        {
            (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
            var surface = new SectorSurface { DiagonalSplit = split };
            surface.SetHeight(split.GetMainCorner(), heights[0] * Click);
            surface.SetHeight(atLowXEnd, heights[1] * Click);
            surface.SetHeight(atHighXEnd, heights[2] * Click);
            surface.SetHeight(split.GetApex(), heights[3] * Click);

            if (heights.Length > 4)
                surface.SetStepDiagonal(heights[4] * Click, heights[5] * Click);

            Sector sector = room.Sectors[X, Z];
            (sector.Floor, sector.Ceiling) = isCeiling ? (default(SectorSurface), surface) : (surface, Level12());

            string warning = CompiledSurface(game, room, isCeiling).Warnings.SingleOrDefault() ?? string.Empty;
            DiagonalStepIssue built = warning.Contains("two halves that cross", StringComparison.Ordinal) ? DiagonalStepIssue.Crossing
                : warning.Contains("heights of its own", StringComparison.Ordinal) ? DiagonalStepIssue.OneSlopeStep
                : warning.Length > 0 ? DiagonalStepIssue.Uneven
                : DiagonalStepIssue.None;
            DiagonalStepIssue found = DiagonalStepIssues.Find(room, new VectorInt2(X, Z), floor: !isCeiling);
            (int riseAtLowXEnd, int riseAtHighXEnd) = surface.GetStepRise();

            // The build is silent about a flat step on a sloped sector in the games with one slope; the check names it.
            if (game == TRVersion.Game.TR2 && built == DiagonalStepIssue.None && heights.Skip(4).All(height => height == heights[3]) && riseAtLowXEnd != riseAtHighXEnd)
                built = DiagonalStepIssue.OneSlopeStep;

            Assert.AreEqual(built, found, $"{split}, {(isCeiling ? "ceiling" : "floor")}, heights {string.Join(' ', heights)}: {warning}");
            kinds.Add(found);
        }

        static SectorSurface Level12()
        {
            var surface = new SectorSurface();
            surface.SetHeight(12 * Click);

            return surface;
        }
    }

    // FloorInfo::IsSurfaceDiagonalStep of the engine takes two halves of a floor for a step when their planes have different heights in the middle of the sector.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    public void TheChecksFindEverySurfaceThatOneSlopeDoesNotHold(TRVersion.Game game)
    {
        (int Held, int Bent, int Steps) open = default, walls = default;

        foreach (DiagonalSplit split in s_splits.Append(DiagonalSplit.None))
        {
            Room room = BuildRoom(game, static _ => { });
            Sector sector = room.Sectors[X, Z];

            foreach ((bool isCeiling, bool isWall, bool isDetached) in Kinds(split))
            {
                for (int shape = 0; shape < 3 * 3 * 3 * 3 * 2; shape++)
                {
                    SectorSurface surface = new Corners(5 + (shape % 3), 5 + (shape / 3 % 3), 5 + (shape / 9 % 3), 5 + (shape / 27 % 3)).ToSurface(Click) with { DiagonalSplit = split };
                    SectorSurface other = new Corners(12, 12, 12, 12).ToSurface(isCeiling ? 0 : Click) with { DiagonalSplit = isWall ? split : DiagonalSplit.None };

                    if (isDetached)
                        surface.SetStepDiagonal(5 * Click, 6 * Click);

                    (sector.Floor, sector.Ceiling) = isCeiling ? (other, surface) : (surface, other);
                    sector.Type = isWall ? SectorType.Wall : SectorType.Floor;

                    // The offsets of a ghost block count as well: they bend a flat surface, and flatten a bent one.
                    sector.GhostBlock = shape < 81 ? null : new GhostBlockInstance { Floor = { XpZn = Click }, Ceiling = { XpZn = Click } };

                    DiagonalStepIssue issue = DiagonalStepIssues.Find(room, new VectorInt2(X, Z), floor: !isCeiling);
                    bool isStep = issue is not (DiagonalStepIssue.None or DiagonalStepIssue.OpenWall);
                    bool isBent = BentSurfacesCheck.IsBent(room, new VectorInt2(X, Z), floor: !isCeiling);
                    bool isHeld = CollisionHolds(game, room, isCeiling);

                    Assert.AreEqual(isHeld, !isStep && !isBent, $"{split}, {(isCeiling ? "ceiling" : "floor")}, wall {isWall}, detached {isDetached}, shape {shape}: step {isStep}, bent {isBent}.");
                    Assert.IsFalse(isStep && isBent, "One finding is enough.");
                    Assert.AreEqual(isWall && !isCeiling, issue == DiagonalStepIssue.OpenWall, "The solid half of a diagonal wall is not solid, whatever its shape.");

                    ref (int Held, int Bent, int Steps) counts = ref isWall ? ref walls : ref open;
                    counts = (counts.Held + (isHeld ? 1 : 0), counts.Bent + (isBent ? 1 : 0), counts.Steps + (isStep ? 1 : 0));
                }
            }
        }

        Assert.IsTrue(open is { Held: > 0, Bent: > 0, Steps: > 0 }, open.ToString());
        Assert.IsTrue(walls is { Held: > 0, Bent: 0, Steps: 0 }, walls.ToString());

        static IEnumerable<(bool IsCeiling, bool IsWall, bool IsDetached)> Kinds(DiagonalSplit split)
        {
            bool[] both = [false, true], no = [false];

            return from isCeiling in both
                   from isWall in split == DiagonalSplit.None ? no : both
                   from isDetached in isWall ? both : no
                   select (isCeiling, isWall, isDetached);
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    public void TheFloorBesideADiagonalWallIsNeverTakenFromTheSolidHalf(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            // The corner of the solid half was raised by four clicks before the sector became a diagonal wall, which raises the two corners on the diagonal with it. The floor beside the wall is drawn at 0.
            Corners drawn = new Corners(4, 4, 4, 4).With(Apex(split), 0);
            Room room = BuildRoom(game, builder => builder
                .DiagonalWall(X, Z, split)
                .FloorCorners(X, Z, drawn.XnZp * Click, drawn.XpZp * Click, drawn.XpZn * Click, drawn.XnZn * Click, split));

            Assert.AreEqual(new Corners(0, 0, 0, 0), WrittenFloor(room, game), split.ToString());
            Assert.IsFalse(BentSurfacesCheck.IsBent(room, new VectorInt2(X, Z), floor: true), split.ToString());
        }
    }

    [TestMethod]
    public void TR2HangsTheSlopeOfThreeCornersAtTheHighestCorner()
    {
        // Only the corner that the slope does not know is raised: the whole floor is flat at its height.
        AssertFloor(new Corners(0, 1, 0, 0), DiagonalSplit.None, new Corners(1, 1, 1, 1));

        // Any other corner makes a slope that is not there at the fourth corner.
        AssertFloor(new Corners(1, 0, 0, 0), DiagonalSplit.None, new Corners(1, 1, 0, 0));

        // A flat step collides at the height of the main half, at that of the step half or at neither, by the direction of its diagonal.
        AssertFloor(new Corners(3, 1, 3, 3), DiagonalSplit.XnZn, new Corners(3, 3, 3, 3));
        AssertFloor(new Corners(3, 3, 3, 1), DiagonalSplit.XpZp, new Corners(1, 1, 1, 1));
        AssertFloor(new Corners(1, 3, 3, 3), DiagonalSplit.XpZn, new Corners(-1, 1, 1, -1));

        static void AssertFloor(Corners drawn, DiagonalSplit split, Corners expected)
        {
            Room room = BuildRoom(TRVersion.Game.TR2, builder => builder.FloorCorners(X, Z, drawn.XnZp * Click, drawn.XpZp * Click, drawn.XpZn * Click, drawn.XnZn * Click, split));

            Assert.AreEqual(expected, WrittenFloor(room, TRVersion.Game.TR2), $"{drawn}, {split}");
            Assert.IsTrue(BentSurfacesCheck.IsBent(room, new VectorInt2(X, Z), floor: true));
        }
    }

    /// <summary>Gets the heights of the one slope that TR1 or TR2 has for the floor of the test sector, about which the build says nothing.</summary>
    private static Corners WrittenFloor(Room room, TRVersion.Game game)
    {
        var reporter = new CollectingProgressReporter();
        Func<Vector3, Vector2, float> collision = ClassicCollision(game, room, isCeiling: false, reporter);
        var written = new Corners(At(SectorEdge.XnZp), At(SectorEdge.XpZp), At(SectorEdge.XpZn), At(SectorEdge.XnZn));

        Assert.AreEqual(0, reporter.Warnings.Count, "The build says nothing.");
        return written;

        int At(SectorEdge corner) => (int)MathF.Round(collision(VertexAt(corner), new Vector2(0.5f, 0.5f)) / Click);
    }

    /// <summary>Gets whether the classic collision of the test sector has the height of each corner of both halves of its surface, or of the open half beside a diagonal wall.</summary>
    private static bool CollisionHolds(TRVersion.Game game, Room room, bool isCeiling)
    {
        SectorSurface surface = room.Sectors[X, Z].GetCollisionSurface(!isCeiling);
        Func<Vector3, Vector2, float> collision = ClassicCollision(game, room, isCeiling, new CollectingProgressReporter());

        bool isWall = room.Sectors[X, Z].IsAnyWall;

        return Enum.GetValues<SectorEdge>().Where(edge => edge < SectorEdge.Count && !(isWall && edge == surface.DiagonalSplit.GetMainCorner()))
            .All(corner => (isWall || Holds(corner, SurfaceHalf.Main)) && Holds(corner, SurfaceHalf.Step));

        bool Holds(SectorEdge corner, SurfaceHalf half)
            => Math.Abs(collision(VertexAt(corner), new Vector2(0.5f, 0.5f)) - surface.GetHeight(corner, half)) < 0.5f;
    }

    private static Vector3 VertexAt(SectorEdge corner)
        => new((X + CornerPosition(corner).X) * Level.SectorSizeUnit, 0.0f, (Z + CornerPosition(corner).Y) * Level.SectorSizeUnit);

    [TestMethod]
    [DataRow(0)]
    [DataRow(21)]
    public void TombEngineMissesOnlyStepsThatTheCheckNames(int roomClicks)
    {
        var seen = new HashSet<(bool IsStep, bool IsMissed, DiagonalStepIssue Issue)>();

        foreach (DiagonalSplit split in s_splits)
        {
            Room room = BuildRoom(TRVersion.Game.TombEngine, builder => builder.FloorCorners(X, Z, 0, 0, 0, 0, split));
            (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();

            for (int shape = 0; shape < 4 * 4 * 4 * 4 * 4; shape++)
            {
                (int main, int low, int high, int stepLow, int stepHigh) = (shape % 4, shape / 4 % 4, shape / 16 % 4, shape / 64 % 4, shape / 256);
                var floor = new SectorSurface { DiagonalSplit = split };

                floor.SetHeight(split.GetMainCorner(), main * Click);
                floor.SetHeight(atLowXEnd, low * Click);
                floor.SetHeight(atHighXEnd, high * Click);
                floor.SetStepDiagonal(stepLow * Click, stepHigh * Click);
                room.Sectors[X, Z].Floor = floor;

                var collision = new RoomSectorShape(room.Sectors[X, Z], true, RoomConnectionType.NoPortal, false, SectorShapeRules.TombEngine);
                bool isStep = (low, high) != (stepLow, stepHigh);
                bool isMissed = isStep && collision.GetSplitPlane(true, roomClicks * Click).Z == collision.GetSplitPlane(false, roomClicks * Click).Z;
                DiagonalStepIssue issue = DiagonalStepIssues.Find(room, new VectorInt2(X, Z), floor: true);
                bool crossesInTheMiddle = isStep && low + high == stepLow + stepHigh;

                Assert.AreEqual(crossesInTheMiddle ? DiagonalStepIssue.MissedStep : DiagonalStepIssue.None, issue, $"{split}, heights {main} {low} {high}, step half {stepLow} {stepHigh}");
                Assert.IsTrue(!isMissed || issue == DiagonalStepIssue.MissedStep, $"{split}, heights {main} {low} {high}, step half {stepLow} {stepHigh}: the engine misses it.");
                seen.Add((isStep, isMissed, issue));
            }
        }

        // The planes are numbers with rounding errors, so the engine sees some of these steps by chance.
        Assert.IsTrue(seen.Contains((true, true, DiagonalStepIssue.MissedStep)), "Steps that the engine misses.");
        Assert.IsTrue(seen.Contains((true, false, DiagonalStepIssue.MissedStep)), "Steps of the same shape that it sees.");
        Assert.IsTrue(seen.Contains((true, false, DiagonalStepIssue.None)), "All other steps.");
    }

    /// <summary>Detaches the step half of the floor or ceiling of the test sector and raises it over the main half at the two ends of the diagonal.</summary>
    /// <param name="riseAtLowXEnd">The rise at the end of the diagonal with the lower X, in clicks.</param>
    /// <param name="riseAtHighXEnd">The rise at the end with the higher X, in clicks.</param>
    private static void DetachStepHalf(Room room, bool isCeiling, int riseAtLowXEnd, int riseAtHighXEnd)
    {
        Sector sector = room.Sectors[X, Z];
        ref SectorSurface surface = ref isCeiling ? ref sector.Ceiling : ref sector.Floor;
        (SectorEdge lowXEnd, SectorEdge highXEnd) = surface.DiagonalSplit.GetDiagonalCorners();

        surface.SetStepDiagonal(surface.GetHeight(lowXEnd) + riseAtLowXEnd * Click, surface.GetHeight(highXEnd) + riseAtHighXEnd * Click);
    }

    /// <summary>Checks that the classic collision of the step half of the test sector is flat at a height, at its three corners.</summary>
    private static void AssertStepHalfCollision(TRVersion.Game game, Room room, bool isCeiling, int clicks, string message)
    {
        var reporter = new CollectingProgressReporter();
        SectorSurface surface = isCeiling ? room.Sectors[X, Z].Ceiling : room.Sectors[X, Z].Floor;
        Func<Vector3, Vector2, float> collision = ClassicCollision(game, room, isCeiling, reporter);

        foreach (var (corner, _) in surface.GetTriangle(SurfaceHalf.Step))
        {
            // A point inside the step half: toward the apex from the middle of the sector.
            Vector2 apex = CornerPosition(surface.DiagonalSplit.GetApex());
            Vector2 inside = new Vector2(0.5f, 0.5f) + (apex - new Vector2(0.5f, 0.5f)) * 0.6f;
            Vector2 position = CornerPosition(corner);
            var vertex = new Vector3((X + position.X) * Level.SectorSizeUnit, 0.0f, (Z + position.Y) * Level.SectorSizeUnit);

            Assert.AreEqual(clicks * Click, collision(vertex, inside), 0.5f, $"{message}: {(isCeiling ? "ceiling" : "floor")} step half at {corner}.");
        }
    }

    /// <summary>Gets what a compiler writes for the floor or ceiling of the test sector: the classic floor data words or the TombEngine planes, and the warnings.</summary>
    private static (string Collision, List<string> Warnings) CompiledSurface(TRVersion.Game game, Room room, bool isCeiling)
    {
        Sector sector = room.Sectors[X, Z];

        if (game == TRVersion.Game.TombEngine)
        {
            var shape = new RoomSectorShape(sector, !isCeiling, RoomConnectionType.NoPortal, sector.IsAnyWall, SectorShapeRules.TombEngine);
            Vector3 first = shape.GetSplitPlane(true, room.Position.Y);
            Vector3 second = shape.GetSplitPlane(false, room.Position.Y);
            return ($"{shape.IsSplit} {first} {second} {shape.GetPlane(room.Position.Y)}", []);
        }

        var reporter = new CollectingProgressReporter();
        var compiler = new LevelCompilerClassicTR(room.Level, "level." + (game == TRVersion.Game.TR2 ? "tr2" : "tr4"), reporter);
        var floorShape = new RoomSectorShape(sector, true, RoomConnectionType.NoPortal, sector.IsAnyWall, SectorShapeRules.OfClassic(EngineSpec.Of(game).Sectors));
        var ceilingShape = new RoomSectorShape(sector, false, RoomConnectionType.NoPortal, sector.IsAnyWall, SectorShapeRules.OfClassic(EngineSpec.Of(game).Sectors));
        var shapeOfSurface = isCeiling ? ceilingShape : floorShape;
        int oppositeExtreme = isCeiling ? floorShape.Min : ceilingShape.Max;
        var floorData = new List<ushort>();
        int lastFunction = -1;

        compiler.BuildFloorDataCollision(shapeOfSurface, oppositeExtreme, isCeiling, floorData, ref lastFunction, room, new VectorInt2(X, Z), game);
        int height = LevelCompilerClassicTR.SectorHeightOf(shapeOfSurface, isCeiling);
        return ($"{height}: {string.Join(" ", floorData.Select(word => word.ToString("x4")))}", reporter.Warnings);
    }

    private static string CompiledSurfaceText(TRVersion.Game game, Room room, bool isCeiling)
    {
        var (collision, warnings) = CompiledSurface(game, room, isCeiling);
        return collision + " warnings: " + string.Join(" ", warnings);
    }

    private static Vector2 CornerPosition(SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => new Vector2(0.0f, 1.0f),
        SectorEdge.XpZp => new Vector2(1.0f, 1.0f),
        SectorEdge.XpZn => new Vector2(1.0f, 0.0f),
        _ => new Vector2(0.0f, 0.0f)
    };

    /// <summary>
    /// Checks that the collision of the floor and the ceiling of the test sector has the height of every corner of the drawn triangles, moved by the offsets of
    /// the ghost block of the sector.
    /// </summary>
    /// <param name="mainHalfOnly">Whether to check only the main half of a diagonal step (the triangle with the split corner).</param>
    /// <returns>The warnings of the compiler.</returns>
    private static List<string> AssertCollisionMatchesRender(TRVersion.Game game, Room room, bool mainHalfOnly, string message)
    {
        var reporter = new CollectingProgressReporter();
        Sector sector = room.Sectors[X, Z];

        foreach (bool isCeiling in new[] { false, true })
        {
            var triangles = DrawnTriangles(room, isCeiling);
            Assert.IsTrue(triangles.Count > 0, $"{message}: the {(isCeiling ? "ceiling" : "floor")} is drawn.");

            Func<Vector3, Vector2, float> collision = game == TRVersion.Game.TombEngine
                ? TombEngineCollision(room, isCeiling)
                : ClassicCollision(game, room, isCeiling, reporter);

            foreach (Vector3[] triangle in triangles)
            {
                var inside = new Vector2(triangle.Average(vertex => vertex.X), triangle.Average(vertex => vertex.Z)) / Level.SectorSizeUnit - new Vector2(X, Z);
                bool isMainHalf = (isCeiling ? sector.Ceiling : sector.Floor).DiagonalSplit switch
                {
                    DiagonalSplit.XnZn => inside.X + inside.Y < 1.0f,
                    DiagonalSplit.XpZp => inside.X + inside.Y > 1.0f,
                    DiagonalSplit.XnZp => inside.Y > inside.X,
                    DiagonalSplit.XpZn => inside.X > inside.Y,
                    _ => true
                };

                if (mainHalfOnly && !isMainHalf)
                    continue;

                foreach (Vector3 vertex in triangle)
                {
                    float height = collision(vertex, inside);
                    SectorEdge corner = Enum.GetValues<SectorEdge>().First(edge => edge < SectorEdge.Count
                        && CornerPosition(edge) == new Vector2(vertex.X, vertex.Z) / Level.SectorSizeUnit - new Vector2(X, Z));
                    int offset = sector.GhostBlock?.GetActingOffsets(!isCeiling).GetHeight(corner) ?? 0;

                    Assert.AreEqual(vertex.Y + offset, height, 0.5f,
                        $"{message}: {(isCeiling ? "ceiling" : "floor")} at ({vertex.X}, {vertex.Z}) in the {(isMainHalf ? "main" : "step")} half.");
                }
            }
        }

        return reporter.Warnings;
    }

    /// <summary>Gets the collision height of a TombEngine surface: the plane of the triangle that contains the inside point.</summary>
    private static Func<Vector3, Vector2, float> TombEngineCollision(Room room, bool isCeiling)
    {
        Sector sector = room.Sectors[X, Z];
        var shape = new RoomSectorShape(sector, !isCeiling, RoomConnectionType.NoPortal, sector.IsAnyWall, SectorShapeRules.TombEngine);
        var center = new Vector2(X + 0.5f, Z + 0.5f) * Level.SectorSizeUnit;

        return (vertex, inside) =>
        {
            // The engine reads the first plane on the positive Z side of the diagonal, the second on the other side. A surface that is not split is
            // one plane, which either triangle gives.
            bool positiveZ = !shape.IsSplit || (shape.SplitDirectionIsXEqualsZ ? inside.Y > inside.X : inside.X + inside.Y > 1.0f);
            Vector3 plane = shape.GetSplitPlane(positiveZ, room.Position.Y);
            float downward = plane.Z + plane.X * (vertex.X - center.X) + plane.Y * (vertex.Z - center.Y);
            return -downward - room.Position.Y;
        };
    }

    /// <summary>Gets the collision height of a classic surface from the floor data the compiler writes for it, read the way the engine reads it.</summary>
    private static Func<Vector3, Vector2, float> ClassicCollision(TRVersion.Game game, Room room, bool isCeiling, CollectingProgressReporter reporter)
    {
        Sector sector = room.Sectors[X, Z];
        var compiler = new LevelCompilerClassicTR(room.Level, "level." + (game == TRVersion.Game.TR2 ? "tr2" : "tr4"), reporter);
        var floorShape = new RoomSectorShape(sector, true, RoomConnectionType.NoPortal, sector.IsAnyWall, SectorShapeRules.OfClassic(EngineSpec.Of(game).Sectors));
        var ceilingShape = new RoomSectorShape(sector, false, RoomConnectionType.NoPortal, sector.IsAnyWall, SectorShapeRules.OfClassic(EngineSpec.Of(game).Sectors));
        var shape = isCeiling ? ceilingShape : floorShape;
        int oppositeExtreme = isCeiling ? floorShape.Min : ceilingShape.Max;
        var floorData = new List<ushort>();
        int lastFunction = -1;

        compiler.BuildFloorDataCollision(shape, oppositeExtreme, isCeiling, floorData, ref lastFunction, room, new VectorInt2(X, Z), game);
        int surfaceHeight = -LevelCompilerClassicTR.SectorHeightOf(shape, isCeiling);

        return (vertex, inside) => Click * ClassicSurfaceReader.HeightAt(surfaceHeight, floorData, isCeiling,
            vertex.X / Level.SectorSizeUnit - X, vertex.Z / Level.SectorSizeUnit - Z, inside.X, inside.Y);
    }

    private static List<Vector3[]> DrawnTriangles(Room room, bool isCeiling)
    {
        room.BuildGeometry();
        RoomFaces faces = room.Drawn;
        var triangles = new List<Vector3[]>();

        foreach ((RoomFace face, int vertex) in faces.GetTriangles())
        {
            Assert.IsTrue(face.Id.TryGetSector(out SectorFaceIdentity identity));

            bool isSurface = isCeiling
                ? identity.Face is SectorFace.Ceiling or SectorFace.Ceiling_Triangle2
                : identity.Face is SectorFace.Floor or SectorFace.Floor_Triangle2;

            if (identity.Position == new VectorInt2(X, Z) && isSurface)
                triangles.Add([faces.Positions[vertex], faces.Positions[vertex + 1], faces.Positions[vertex + 2]]);
        }

        return triangles;
    }

    private static Room BuildRoom(TRVersion.Game game, Action<RoomBuilder> shape)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder room = builder.AddRoom("Room", 5, 5);

        shape(room);
        builder.Build();
        return room.Room;
    }

    /// <summary>Gets the corner opposite the split corner: the apex of the step half.</summary>
    private static SectorEdge Apex(DiagonalSplit split) => split switch
    {
        DiagonalSplit.XnZn => SectorEdge.XpZp,
        DiagonalSplit.XnZp => SectorEdge.XpZn,
        DiagonalSplit.XpZn => SectorEdge.XnZp,
        _ => SectorEdge.XnZn
    };

    /// <summary>Gets one of the two corners on the diagonal of a split.</summary>
    private static SectorEdge DiagonalEnd(DiagonalSplit split, bool first) => split switch
    {
        DiagonalSplit.XnZn or DiagonalSplit.XpZp => first ? SectorEdge.XnZp : SectorEdge.XpZn,
        _ => first ? SectorEdge.XnZn : SectorEdge.XpZp
    };

    /// <summary>The heights of the four corners of a surface, in clicks.</summary>
    private readonly record struct Corners(int XnZp, int XpZp, int XpZn, int XnZn)
    {
        public Corners With(SectorEdge corner, int height) => corner switch
        {
            SectorEdge.XnZp => this with { XnZp = height },
            SectorEdge.XpZp => this with { XpZp = height },
            SectorEdge.XpZn => this with { XpZn = height },
            _ => this with { XnZn = height }
        };

        public SectorSurface ToSurface(int unit)
            => new() { XnZp = XnZp * unit, XpZp = XpZp * unit, XpZn = XpZn * unit, XnZn = XnZn * unit };
    }
}
