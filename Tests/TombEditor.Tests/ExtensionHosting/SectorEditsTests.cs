using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Numerics;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Lighting;
using TombEditor.Rooms;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Utils;
using static TombEditor.Tests.ExtensionHosting.SectorEditRig;
using SectorCorner = TombEditor.Extensions.SectorCorner;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What an edit of sectors refuses, what it leaves out, and how often it builds and lights a room.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SectorEditsTests
{
    [TestMethod]
    public void OneWrongChange_AndNothingIsDone()
    {
        using var rig = new SectorEditRig(TRVersion.Game.TR2);
        PickedTexture tile = PickedTexture.FromRectangle(rig.File, 0, 0, 64, 64);

        (string Name, LevelChange Change, string Reason)[] wrong =
        [
            ("room gone", new ChangeSector(new RoomId(-1), 1, 1), "The level does not have this room any more."),
            ("sector outside", rig.Change(new VectorInt2(3, 20)), "The room has 20 by 20 sectors, and this one is outside of it."),
            ("sector twice", rig.Change(Flat), "The sector is named by two changes."),
            ("floor in the outer wall", rig.Change(Door) with { Kind = LevelSectorKind.Floor }, "A sector of the outer wall stays one, and no other sector can become one."),
            ("outer wall inside", rig.Change(Slope) with { Kind = LevelSectorKind.Border }, "A sector of the outer wall stays one, and no other sector can become one."),
            ("diagonal in a wall", Floor(Wall, new SurfaceChange { Diagonal = SectorCorner.NorthEast }), "A whole wall has no diagonal."),
            ("diagonal in the outer wall", Ceiling(Door, new SurfaceChange { Diagonal = SectorCorner.NorthEast }), "A whole wall has no diagonal."),
            ("diagonal wall without a diagonal", Floor(DiagonalWall, new SurfaceChange { Diagonal = SectorCorner.None }), "A diagonal wall has the same corner on its floor and its ceiling."),
            ("diagonal wall with two diagonals", rig.Change(Slope) with { Kind = LevelSectorKind.DiagonalWall, Floor = new SurfaceChange { Diagonal = SectorCorner.NorthEast }, Ceiling = new SurfaceChange { Diagonal = SectorCorner.NorthWest } }, "A diagonal wall has the same corner on its floor and its ceiling."),
            ("half without a diagonal", Floor(Slope, new SurfaceChange { Step = new StepEnds(0, 0) }), "A surface without a diagonal has no second half."),
            ("half turned round", Floor(FloorStep, new SurfaceChange { Step = new StepEnds(9 * Click, 9 * Click) }), "The second half of a diagonal step cannot be past the main half at both ends, and in a diagonal wall not at all."),
            ("flat half turned round", Floor(FloorStep, new SurfaceChange { Heights = new CornerHeights(8 * Click, 8 * Click, 9 * Click, 8 * Click) }), "The second half of a diagonal step cannot be past the main half at both ends, and in a diagonal wall not at all."),
            ("half above the wall", Floor(DiagonalWall, new SurfaceChange { Step = new StepEnds(7 * Click, 0) }), "The second half of a diagonal step cannot be past the main half at both ends, and in a diagonal wall not at all."),
            ("half above the ceiling", Floor(Crossing, new SurfaceChange { Step = new StepEnds(Height + 1, 0) }), "The floor would be above the ceiling."),
            ("floor above the ceiling", Floor(Slope, new SurfaceChange { Heights = new CornerHeights(0, 0, 0, Height + 1) }), "The floor would be above the ceiling."),
            ("ceiling below the floor", Ceiling(Pillar, new SurfaceChange { Heights = new CornerHeights(12 * Click - 1) }), "The floor would be above the ceiling."),
            ("both past each other", rig.Change(Slope) with { Floor = new SurfaceChange { Heights = new CornerHeights(1) }, Ceiling = new SurfaceChange { Heights = new CornerHeights(0) } }, "The floor would be above the ceiling."),
            ("height", Floor(Slope, new SurfaceChange { Heights = new CornerHeights(int.MinValue) }), "A height has to be from -1048576 to 1048576."),
            ("splits", Floor(Slope, new SurfaceChange { Splits = [.. Enumerable.Repeat(new CornerHeights(-1), 9)] }), "A floor or a ceiling can have 8 extra splits."),
            ("split above the floor", Floor(Slope, new SurfaceChange { Splits = [new CornerHeights(Click)] }), "The splits of a floor go down from it and those of a ceiling up, each at or beyond the one before."),
            ("splits in the wrong order", Ceiling(Slope, new SurfaceChange { Splits = [new CornerHeights(Height + 2), new CornerHeights(Height + 1)] }), "The splits of a floor go down from it and those of a ceiling up, each at or beyond the one before."),
            ("not folded", Floor(Saddle, new SurfaceChange { Fold = SurfaceFold.None }), "A surface that is not flat has to be folded."),
            ("no known fold", Floor(Saddle, new SurfaceChange { Fold = (SurfaceFold)9 }), "There is no SurfaceFold with the number 9."),
            ("no known corner", Ceiling(Slope, new SurfaceChange { Diagonal = (SectorCorner)9 }), "There is no SectorCorner with the number 9."),
            ("no known kind", rig.Change(Slope) with { Kind = (LevelSectorKind)9 }, "There is no LevelSectorKind with the number 9."),
            ("step folded", Floor(FloorStep, new SurfaceChange { Fold = SurfaceFold.SouthWestToNorthEast }), "A surface with a diagonal step is not folded."),
            ("flag", rig.Change(Slope) with { Flags = LevelSectorFlags.Box | LevelSectorFlags.MonkeySwing }, "The engine of the level does not have these sector flags: MonkeySwing."),
            ("face twice", Texture(new FaceTexture(LevelFace.Floor, tile), new FaceTexture(LevelFace.Floor, null)), "A face is named twice."),
            ("half and whole", Texture(new FaceTexture(LevelFace.FloorHalf(SectorCorner.NorthEast), tile), new FaceTexture(LevelFace.Floor, tile)), "A face is named twice."),
            ("file", Texture(new FaceTexture(LevelFace.Floor, tile with { File = "Grass.png" })), "The level has no loaded texture 'Grass.png'."),
            ("blend mode", Texture(new FaceTexture(LevelFace.Floor, tile with { Blend = "Loud" })), "The engine of the level has no blend mode 'Loud'."),
            ("two blend modes", Texture(new FaceTexture(LevelFace.Floor, tile with { Blend = "Normal, Additive" })), "The engine of the level has no blend mode 'Normal, Additive'."),
            ("number of a blend mode", Texture(new FaceTexture(LevelFace.Floor, tile with { Blend = "0" })), "The engine of the level has no blend mode '0'."),
            ("blend mode of another engine", Texture(new FaceTexture(LevelFace.Floor, tile with { Blend = "Screen" })), "The engine of the level has no blend mode 'Screen'."),
            ("corner outside", Texture(new FaceTexture(LevelFace.Floor, tile with { Corner1 = new Vector2(257, 0) })), "A corner of the texture is outside of the picture, which is 256 by 512 pixels large."),
            ("corner that is no number", Texture(new FaceTexture(LevelFace.Floor, tile with { Corner1 = new Vector2(float.NaN, 0) })), "A corner of the texture is outside of the picture, which is 256 by 512 pixels large."),
            ("no area", Texture(new FaceTexture(LevelFace.Floor, new PickedTexture(rig.File))), "The part of the texture has no area.")
        ];

        string before = rig.Save();

        foreach ((string name, LevelChange change, string reason) in wrong)
        {
            LevelEditOutcome outcome = rig.Apply(
                Floor(Flat, new SurfaceChange { Heights = new CornerHeights(Click) }) with { Textures = [new FaceTexture(LevelFace.Floor, tile)] },
                new ChangeRoom(rig.Base.IdOf(rig.Hall)) { Name = "Changed" }, change);

            Assert.AreEqual((LevelEditOutcomeKind.Refused, reason, 2), (outcome.Kind, outcome.Reason, outcome.RefusedChange), name);
            Assert.AreEqual(before, rig.Save(), name);
        }

        Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);
        Assert.IsFalse(rig.Base.Workspace.Document.HasUnsavedChanges);

        ChangeSector Floor(VectorInt2 sector, SurfaceChange floor)
            => rig.Change(sector) with { Floor = floor };

        ChangeSector Ceiling(VectorInt2 sector, SurfaceChange ceiling)
            => rig.Change(sector) with { Ceiling = ceiling };

        ChangeSector Texture(params FaceTexture[] textures)
            => rig.Change(Saddle) with { Textures = textures };
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void WhatTheSectorsHaveAlready_IsNoStep(TRVersion.Game version)
    {
        using var rig = new SectorEditRig(version);

        // Old levels can hold what the rules of the editor would not make.
        rig.Hall.Sectors[2, 12].Floor.SetHeight(Height + Click);
        rig.Hall.Sectors[2, 12].Flags = SectorFlags.Monkey | SectorFlags.DeathElectricity;
        rig.Hall.Sectors[2, 14].ExtraFloorSplits.Add(new(Click));
        rig.Rebuild();

        string before = rig.Save();
        LevelChange[] changes = [.. new[] { rig.Hall, rig.Next }.SelectMany(room => rig.Read(room).Sectors.Select(sector => Copy(rig.Base.IdOf(room), sector)))];
        LevelEditOutcome outcome = rig.Apply(changes);

        Assert.AreEqual((LevelEditOutcomeKind.Unchanged, null, 0), (outcome.Kind, outcome.Reason, outcome.MissingFaces.Count));
        Assert.AreEqual(before, rig.Save());
        Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);
        Assert.IsFalse(rig.Base.Workspace.Document.HasUnsavedChanges);

        outcome = rig.Apply(rig.Change(Flat) with { Floor = new SurfaceChange { Fold = SurfaceFold.NorthWestToSouthEast } }, rig.Change(Slope));
        Assert.AreEqual((LevelEditOutcomeKind.Unchanged, null), (outcome.Kind, outcome.Reason), "A flat floor shows no fold.");
    }

    [TestMethod]
    public void AWholeWallWithAPastedDiagonal_TakesItsValuesBack()
    {
        using var rig = new SectorEditRig();
        var border = new VectorInt2(0, 3);

        SectorPaste.Apply(rig.Level, rig.Hall, new RectangleInt2(border, border), null, new[,] { { rig.Hall.GetSector(FloorStep).Clone() } });
        rig.Rebuild();

        LevelSector read = rig.Read(border);
        LevelEditOutcome outcome = rig.Apply(Copy(rig.Base.IdOf(rig.Hall), read));

        Assert.AreEqual((LevelSectorKind.Border, SectorCorner.NorthWest), (read.Kind, read.Floor.Diagonal));
        Assert.AreEqual((LevelEditOutcomeKind.Unchanged, null), (outcome.Kind, outcome.Reason));

        const string Refusal = "A whole wall has no diagonal.";
        Assert.AreEqual(Refusal, rig.Apply(rig.Change(border) with { Floor = new SurfaceChange { Diagonal = SectorCorner.SouthEast } }).Reason);
        Assert.AreEqual(Refusal, rig.Apply(rig.Change(border) with { Ceiling = new SurfaceChange { Diagonal = SectorCorner.NorthWest } }).Reason);
        Assert.AreEqual(Refusal, rig.Apply(rig.Change(FloorStep) with { Kind = LevelSectorKind.Wall, Floor = new SurfaceChange { Diagonal = SectorCorner.NorthWest } }).Reason);
    }

    [TestMethod]
    public void ADiagonalWallThatBecomesAStepAtTheSameCorner_KeepsItsHeights()
    {
        using var rig = new SectorEditRig();
        rig.Apply(rig.Change(DiagonalWall) with
        {
            Floor = new SurfaceChange { Heights = new CornerHeights(5 * Click, 2 * Click, 6 * Click, 7 * Click) },
            Ceiling = new SurfaceChange { Heights = new CornerHeights(18 * Click, 19 * Click, 17 * Click, 16 * Click) }
        });
        LevelSector before = rig.Read(DiagonalWall);

        LevelEditOutcome outcome = rig.Apply(rig.Change(DiagonalWall) with { Kind = LevelSectorKind.Floor, Floor = new SurfaceChange { Diagonal = before.Floor.Diagonal } });
        LevelSector after = rig.Read(DiagonalWall);

        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), (outcome.Kind, outcome.Reason));
        Assert.AreEqual((LevelSectorKind.Floor, before.Floor.Heights, before.Floor.Diagonal, before.Floor.Step), (after.Kind, after.Floor.Heights, after.Floor.Diagonal, after.Floor.Step));
        Assert.AreEqual((before.Ceiling.Heights, SectorCorner.None), (after.Ceiling.Heights, after.Ceiling.Diagonal), "A step that is not named goes.");

        rig.Base.Workspace.Undo.Undo();
        rig.Apply(rig.Change(DiagonalWall) with { Kind = LevelSectorKind.Floor, Ceiling = new SurfaceChange { Diagonal = before.Ceiling.Diagonal } });
        after = rig.Read(DiagonalWall);
        Assert.AreEqual((before.Ceiling.Heights, before.Ceiling.Diagonal, before.Ceiling.Step), (after.Ceiling.Heights, after.Ceiling.Diagonal, after.Ceiling.Step));
        Assert.AreEqual((before.Floor.Heights, SectorCorner.None), (after.Floor.Heights, after.Floor.Diagonal));
    }

    [TestMethod]
    public void AStepKeptFromADiagonalWall_IsNotTurnedRound()
    {
        using var rig = new SectorEditRig();

        // The flat open half is above the wall, which only a diagonal wall can have.
        Sector sector = rig.Hall.GetSector(DiagonalWall);
        sector.Floor.JoinStepHalf();
        sector.Floor.SetHeight(SectorEdge.XpZp, 9 * Click);
        rig.Rebuild();

        LevelEditOutcome outcome = rig.Apply(rig.Change(DiagonalWall) with { Kind = LevelSectorKind.Floor, Floor = new SurfaceChange { Diagonal = SectorCorner.SouthWest } });
        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), (outcome.Kind, outcome.Reason));
        Assert.AreEqual((new CornerHeights(6 * Click), new StepEnds(6 * Click, 6 * Click)), (rig.Read(DiagonalWall).Floor.Heights, rig.Read(DiagonalWall).Floor.Step));
    }

    [TestMethod]
    public void ANewDiagonalWall_ComparesOnlyTheHeightsThatItGets()
    {
        using var rig = new SectorEditRig();
        var sloped = new CornerHeights(2 * Click, 2 * Click, 8 * Click, 8 * Click);
        rig.Apply(rig.Change(Slope) with { Ceiling = new SurfaceChange { Heights = sloped } });

        // A higher ceiling does not lower the floor.
        LevelSector made = Make(rig.Change(Slope) with { Ceiling = new SurfaceChange { Heights = new CornerHeights(Height) } });
        Assert.AreEqual((new CornerHeights(0, 4 * Click, 4 * Click, 4 * Click), new CornerHeights(Height)), (made.Floor.Heights, made.Ceiling.Heights));

        // Without one, the floor makes way for the wall under the ceiling that is there, also when that one is given.
        var lowered = new CornerHeights(0, 2 * Click, 2 * Click, 2 * Click);
        Assert.AreEqual((lowered, sloped), GetHeights(Make(rig.Change(Slope))));
        Assert.AreEqual((lowered, sloped), GetHeights(Make(rig.Change(Slope) with { Ceiling = new SurfaceChange { Heights = sloped } })));

        // A lower floor leaves the ceiling, and the wall stands at its highest corner.
        made = Make(rig.Change(Slope) with { Floor = new SurfaceChange { Heights = new CornerHeights(0, Click, 0, 0) } });
        Assert.AreEqual((new CornerHeights(0, Click, 0, 0), sloped, SectorCorner.NorthEast), (made.Floor.Heights, made.Ceiling.Heights, made.Floor.Diagonal));

        // The open half stays when the wall rises above it, in the floor and, the other way up, in the ceiling.
        made = Make(rig.Change(Crossing) with { Floor = new SurfaceChange { Heights = new CornerHeights(9 * Click, 9 * Click, 4 * Click, 9 * Click) } });
        Assert.AreEqual(new StepEnds(8 * Click, 3 * Click), made.Floor.Step);

        rig.Apply(rig.Change(Crossing) with { Ceiling = new SurfaceChange { Diagonal = SectorCorner.NorthWest, Heights = new CornerHeights(17 * Click), Step = new StepEnds(16 * Click, 19 * Click) } });
        made = Make(rig.Change(Crossing) with { Ceiling = new SurfaceChange { Heights = new CornerHeights(15 * Click) } });
        Assert.AreEqual(new StepEnds(16 * Click, 19 * Click), made.Ceiling.Step);

        // A ceiling below the floor is refused, as without another kind.
        string before = rig.Save();
        Assert.AreEqual("The floor would be above the ceiling.", rig.Apply(rig.Change(Slope) with { Kind = LevelSectorKind.DiagonalWall, Ceiling = new SurfaceChange { Heights = new CornerHeights(3 * Click) } }).Reason);
        Assert.AreEqual(before, rig.Save());

        LevelSector Make(ChangeSector change)
        {
            LevelEditOutcome outcome = rig.Apply(change with { Kind = LevelSectorKind.DiagonalWall });
            Assert.AreEqual((LevelEditOutcomeKind.Applied, null), (outcome.Kind, outcome.Reason));

            LevelSector read = rig.Read(new VectorInt2(change.X, change.Z));
            rig.Base.Workspace.Undo.Undo();

            return read;
        }

        static (CornerHeights Floor, CornerHeights Ceiling) GetHeights(LevelSector sector)
            => (sector.Floor.Heights, sector.Ceiling.Heights);
    }

    [TestMethod]
    public void HeightsThatNobodyGives_AreNotMovedForTheOtherSurface()
    {
        using var rig = new SectorEditRig();
        var low = new CornerHeights(2 * Click, 2 * Click, 8 * Click, 8 * Click);
        rig.Apply(rig.Change(Slope) with { Ceiling = new SurfaceChange { Heights = low } });
        rig.Apply(rig.Change(Crossing) with { Ceiling = new SurfaceChange { Diagonal = SectorCorner.NorthWest, Heights = new CornerHeights(10 * Click), Step = new StepEnds(11 * Click, 11 * Click) } });

        // By hand, a floor corner can be above another corner of the ceiling.
        rig.Base.Workspace.Get<SectorServices>().Raise(rig.Hall, new RectangleInt2(CeilingStep, CeilingStep), 18 * Click, SectorVerticalPart.QA, false, false, ArrowType.CornerSW);

        ChangeSector floorStep = rig.Change(Crossing) with { Floor = new SurfaceChange { Step = new StepEnds(12 * Click, 3 * Click) } };

        (string Name, ChangeSector Change)[] refused =
        [
            ("a new diagonal wall with a step in its ceiling", rig.Change(Slope) with { Kind = LevelSectorKind.DiagonalWall, Ceiling = new SurfaceChange { Step = new StepEnds(9 * Click, 9 * Click) } }),
            ("a half of the floor above the ceiling", floorStep),
            ("the same with a half of the ceiling", floorStep with { Ceiling = new SurfaceChange { Step = new StepEnds(13 * Click, 13 * Click) } }),
            ("a half of a ceiling below the floor", rig.Change(CeilingStep) with { Ceiling = new SurfaceChange { Step = new StepEnds(19 * Click, 19 * Click) } })
        ];

        string before = rig.Save();

        foreach ((string name, ChangeSector change) in refused)
        {
            LevelEditOutcome outcome = rig.Apply(change);

            Assert.AreEqual((LevelEditOutcomeKind.Refused, "The floor would be above the ceiling."), (outcome.Kind, outcome.Reason), name);
            Assert.AreEqual(before, rig.Save(), name);
        }

        // New splits do not put the surface in order.
        LevelSector read = rig.Read(CeilingStep);
        LevelEditOutcome split = rig.Apply(rig.Change(CeilingStep) with { Ceiling = new SurfaceChange { Splits = [new CornerHeights(25 * Click)] } });
        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), (split.Kind, split.Reason));
        Assert.AreEqual((read.Ceiling.Heights, read.Ceiling.Step, read.Floor.Heights), (rig.Read(CeilingStep).Ceiling.Heights, rig.Read(CeilingStep).Ceiling.Step, rig.Read(CeilingStep).Floor.Heights));
    }

    [TestMethod]
    public void ANewCeilingStep_LevelsTheCornersBesideIt_ButNotInANewDiagonalWall()
    {
        using var rig = new SectorEditRig();
        var sloped = new CornerHeights(10 * Click, 11 * Click, 12 * Click, 13 * Click);
        var step = new SurfaceChange { Diagonal = SectorCorner.SouthEast, Step = new StepEnds(14 * Click, 15 * Click) };
        rig.Apply(rig.Change(Slope) with { Ceiling = new SurfaceChange { Heights = sloped } });

        Assert.AreEqual((new CornerHeights(10 * Click, 12 * Click, 12 * Click, 12 * Click), step.Step), Make(rig.Change(Slope) with { Ceiling = step }));

        // A flat half would be below the main half at both ends, so its corner goes up to it.
        Assert.AreEqual((new CornerHeights(12 * Click), new StepEnds(12 * Click, 12 * Click)), Make(rig.Change(Slope) with { Ceiling = step with { Step = null } }));
        Assert.AreEqual((sloped, step.Step), Make(rig.Change(Slope) with { Kind = LevelSectorKind.DiagonalWall, Ceiling = step }));

        // The corners go up to the highest one of the floor.
        rig.Apply(rig.Change(Slope) with { Ceiling = new SurfaceChange { Heights = new CornerHeights(2 * Click, 2 * Click, 8 * Click, 8 * Click) } });
        Assert.AreEqual((new CornerHeights(4 * Click, 4 * Click, 8 * Click, 4 * Click), step.Step), Make(rig.Change(Slope) with { Ceiling = step with { Diagonal = SectorCorner.NorthWest } }));

        (CornerHeights Heights, StepEnds? Step) Make(ChangeSector change)
        {
            LevelEditOutcome outcome = rig.Apply(change);
            Assert.AreEqual((LevelEditOutcomeKind.Applied, null), (outcome.Kind, outcome.Reason));

            LevelSurface made = rig.Read(Slope).Ceiling;
            rig.Base.Workspace.Undo.Undo();

            return (made.Heights, made.Step);
        }
    }

    [TestMethod]
    public void OnlyAFlatHalf_CanBeAboveADiagonalWall()
    {
        using var rig = new SectorEditRig();
        ChangeSector change = rig.Change(DiagonalWall) with { Floor = new SurfaceChange { Heights = new CornerHeights(6 * Click, 9 * Click, 6 * Click, 6 * Click), Step = new StepEnds(9 * Click, 9 * Click) } };

        Assert.AreEqual(LevelEditOutcomeKind.Applied, rig.Apply(change).Kind);
        Assert.AreEqual((change.Floor.Heights, change.Floor.Step), (rig.Read(DiagonalWall).Floor.Heights, rig.Read(DiagonalWall).Floor.Step));
        Assert.AreEqual(LevelEditOutcomeKind.Refused, rig.Apply(change with { Floor = change.Floor with { Step = new StepEnds(8 * Click, 9 * Click) } }).Kind);
    }

    [TestMethod]
    public async Task WhileTheUserDragsOrALevelIsBuilt_NoSectorChanges()
    {
        using var rig = new SectorEditRig();
        var builds = rig.Base.Services.GetRequiredService<LevelBuilds>();
        LevelChange[] changes = [rig.Change(Flat) with { Kind = LevelSectorKind.Wall, Flags = LevelSectorFlags.Box }];
        string before = rig.Save();
        LevelEditOutcome? inBuild = null;

        rig.Base.User.IsDragging = true;
        Assert.AreEqual((LevelEditOutcomeKind.Refused, "Something is being dragged right now."), GetEnd(rig.Apply(changes)));
        rig.Base.User.IsDragging = false;

        // The window of a build stays open as long as it works.
        rig.Base.User.IsWindowOpen = true;
        Assert.AreEqual((LevelEditOutcomeKind.Refused, "Close the window that is open over the main window first."), GetEnd(rig.Apply(changes)));
        rig.Base.User.IsWindowOpen = false;

        builds.For("Late").AddStep(async _ => inBuild = await rig.Base.Edits.ApplyAsync(new LevelEdit("Tidy up", changes)));
        await Task.Run(() => builds.RunSteps("Level.ten", isPreview: false, new Mock<IProgressReporter>().Object, CancellationToken.None));
        Assert.AreEqual((LevelEditOutcomeKind.Refused, "The level cannot be changed by the work before a build."), GetEnd(inBuild!));

        Assert.AreEqual(before, rig.Save());
        Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);
        Assert.AreEqual(LevelEditOutcomeKind.Applied, rig.Apply(changes).Kind);

        static (LevelEditOutcomeKind Kind, string? Reason) GetEnd(LevelEditOutcome outcome)
            => (outcome.Kind, outcome.Reason);
    }

    [TestMethod]
    public async Task AnEditOfAnotherThread_WaitsForTheUiThread_AndCanBeCanceledUntilThen()
    {
        using var rig = new SectorEditRig();
        var thread = new WaitingDispatcher();
        var edits = ActivatorUtilities.CreateInstance<LevelEdits>(rig.Base.Services, ExtensionServiceAccess.Describe("Test"), thread);
        using var cancellation = new CancellationTokenSource();
        string before = rig.Save();

        Task<LevelEditOutcome> canceled = await StartAsync(new CornerHeights(Click), cancellation.Token);
        cancellation.Cancel();
        thread.Run();
        Assert.IsTrue(canceled.IsCanceled);
        Assert.AreEqual(before, rig.Save());
        Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);

        Task<LevelEditOutcome> waiting = await StartAsync(new CornerHeights(2 * Click), CancellationToken.None);
        Assert.IsFalse(waiting.IsCompleted);
        Assert.AreEqual(before, rig.Save());
        thread.Run();
        Assert.AreEqual((LevelEditOutcomeKind.Applied, 2 * Click), ((await waiting).Kind, rig.Read(Flat).Floor.Heights.Highest));

        rig.Base.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
        Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);

        // The task of the edit stays inside of another one, because it ends only when the UI thread goes on.
        async Task<Task<LevelEditOutcome>> StartAsync(CornerHeights heights, CancellationToken token)
            => await Task.Factory.StartNew(() => edits.ApplyAsync(new LevelEdit("Tidy up", [rig.Change(Flat) with { Floor = new SurfaceChange { Heights = heights } }]), token));
    }

    [TestMethod]
    public void AFaceThatTheSectorDoesNotShow_IsLeftOutAndTold()
    {
        using var rig = new SectorEditRig();
        PickedTexture tile = PickedTexture.FromRectangle(rig.File, 0, 0, 64, 64);
        LevelFace step = LevelFace.Wall(SectorSide.West, WallPart.BelowFloor);
        LevelFace half = LevelFace.FloorHalf(SectorCorner.NorthEast);

        LevelEditOutcome outcome = rig.Apply(
            rig.Change(Flat) with { Floor = new SurfaceChange { Heights = new CornerHeights(Click) }, Textures = [new FaceTexture(step, tile), new FaceTexture(half, tile)] },
            rig.Change(Saddle) with { Textures = [new FaceTexture(LevelFace.Floor, tile) { IsFitted = true }] });

        Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome.Kind, outcome.Reason);
        CollectionAssert.AreEqual(new[] { new MissingFace(rig.Base.IdOf(rig.Hall), Flat.X, Flat.Y, half), new MissingFace(rig.Base.IdOf(rig.Hall), Saddle.X, Saddle.Y, LevelFace.Floor) }, outcome.MissingFaces.ToArray());
        Assert.AreEqual(tile, rig.Read(Flat).Faces.Single(face => face.Face == step).Texture);

        outcome = rig.Apply(rig.Change(Slope) with { Textures = [new FaceTexture(LevelFace.Wall(SectorSide.Diagonal, WallPart.Middle), tile)] });
        Assert.AreEqual((LevelEditOutcomeKind.Unchanged, 1), (outcome.Kind, outcome.MissingFaces.Count));
    }

    [TestMethod]
    public void EachRoomIsBuiltAndLitOnce_AndTheOthersStay()
    {
        using var rig = new SectorEditRig();
        var messenger = rig.Base.Services.GetRequiredService<IMessenger>();
        List<string> heard = [];

        rig.Base.Workspace.Modes.SwitchMode(EditorMode.Lighting);
        messenger.Register<RoomGeometryChangedMessage>(this, (_, message) => heard.Add("built " + message.Room.Name));
        messenger.Register<RoomSectorPropertiesChangedMessage>(this, (_, message) => heard.Add("marked " + message.Room.Name));
        messenger.Register<RoomTextureChangedMessage>(this, (_, message) => heard.Add("textured " + message.Room.Name));
        messenger.Register<RoomsRelitMessage>(this, (_, message) => heard.AddRange(message.Rooms.Select(static room => "lit " + room.Name)));

        // What one build adds.
        int before = rig.Hall.Drawn.Version;
        rig.Hall.Rebuild(relight: true);
        int build = rig.Hall.Drawn.Version - before;

        Room[] rooms = [rig.Hall, rig.Next, rig.Base.Attic];
        int[] versions = [.. rooms.Select(static room => room.Drawn.Version)];

        LevelEditOutcome outcome = rig.Apply(
        [
            .. Enumerable.Range(1, 18).SelectMany(x => Enumerable.Range(1, 18).Select(z => rig.Change(new VectorInt2(x, z)) with { Kind = LevelSectorKind.Floor, Floor = new SurfaceChange { Heights = new CornerHeights((x + z) % 3 * Click), Splits = [] } })),
            new ChangeSector(rig.Base.IdOf(rig.Next), 3, 3) { Floor = new SurfaceChange { Heights = new CornerHeights(Click) } },
            new AddObject(LevelObjectKind.Light, rig.Base.IdOf(rig.Hall), rig.Hall.WorldPos + new Vector3(4096)),
            new AddObject(LevelObjectKind.Light, rig.Base.IdOf(rig.Base.Attic), rig.Base.Attic.WorldPos + new Vector3(2048))
        ]);

        Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome.Kind, outcome.Reason);
        CollectionAssert.AreEqual(new[] { build, build, 0 }, rooms.Zip(versions, static (room, version) => room.Drawn.Version - version).ToArray());
        Assert.AreEqual("built Room 0, built Next, marked Room 0, lit Attic", string.Join(", ", heard));
        Assert.IsFalse(rooms.Any(static room => room.PendingRelight));

        // The new light is in the light of the build.
        Vector3[] colors = [.. rig.Hall.Drawn.Colors];
        rig.Hall.Rebuild(relight: true);
        CollectionAssert.AreEqual(rig.Hall.Drawn.Colors.ToArray(), colors);

        heard.Clear();
        versions = [.. rooms.Select(static room => room.Drawn.Version)];
        rig.Apply(rig.Change(Flat) with { Flags = LevelSectorFlags.Box });
        rig.Apply(rig.Change(Slope) with { Textures = [new FaceTexture(LevelFace.Floor, new PickedTexture((string?)null))] });
        Assert.AreEqual("marked Room 0, textured Room 0", string.Join(", ", heard), "Flags and textures need no build.");
        CollectionAssert.AreEqual(new[] { 1, 0, 0 }, rooms.Zip(versions, static (room, version) => room.Drawn.Version - version).ToArray());
    }

    [TestMethod]
    public void AFailureOnTheWay_TakesAllOfItBack()
    {
        foreach (bool isLast in new[] { false, true })
        {
            using var rig = new SectorEditRig();
            string before = rig.Save();
            bool isBroken = true;

            // The view fails after the build, or after the textures too.
            var messenger = rig.Base.Services.GetRequiredService<IMessenger>();

            if (isLast)
                messenger.Register<RoomTextureChangedMessage>(this, (_, _) => Break());
            else
                messenger.Register<RoomGeometryChangedMessage>(this, (_, _) => Break());

            LevelChange[] changes =
            [
                new ChangeObject(rig.Base.IdOf(rig.Base.Wolf)) { Ocb = 5 },
                rig.Change(Slope) with { Kind = LevelSectorKind.Wall },
                rig.Change(Flat) with { Floor = new SurfaceChange { Heights = new CornerHeights(Click) }, Flags = LevelSectorFlags.Box, Textures = [new FaceTexture(LevelFace.Ceiling, PickedTexture.FromRectangle(rig.File, 0, 0, 64, 64))] },
                new ChangeSector(rig.Base.IdOf(rig.Next), 3, 3) { Floor = new SurfaceChange { Heights = new CornerHeights(Click) } }
            ];

            LevelEditOutcome outcome = rig.Apply(changes);

            Assert.AreEqual((LevelEditOutcomeKind.Refused, "The change failed: The view is broken."), (outcome.Kind, outcome.Reason));
            Assert.AreEqual(before, rig.Save());
            Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);

            Assert.AreEqual(LevelEditOutcomeKind.Applied, rig.Apply(changes).Kind);
            rig.Base.Workspace.Undo.Undo();
            Assert.AreEqual(before, rig.Save());
            Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);

            void Break()
            {
                if (!isBroken)
                    return;

                isBroken = false;
                throw new InvalidOperationException("The view is broken.");
            }
        }
    }

    [TestMethod]
    public void AFlipRoomIsARoomOfItsOwn_AndTheRoomBehindAPortalIsBuiltWithBoth()
    {
        using var rig = new SectorEditRig();

        rig.Base.Workspace.Get<FlipRooms>().Make(rig.Next, 1);

        Room flipped = rig.Next.AlternateRoom;
        rig.Rebuild();

        int[] versions = [.. new[] { rig.Hall, rig.Next, flipped }.Select(static room => room.Drawn.Version)];
        LevelEditOutcome outcome = rig.Apply(new ChangeSector(rig.Base.IdOf(rig.Next), DoorBehind.X, DoorBehind.Y) { Floor = new SurfaceChange { Heights = new CornerHeights(5 * Click) } });

        Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome.Kind, outcome.Reason);
        Assert.AreEqual((5 * Click, 2 * Click), (rig.Next.GetSector(DoorBehind).Floor.Max, flipped.GetSector(DoorBehind).Floor.Max));
        Assert.IsTrue(new[] { rig.Hall, rig.Next, flipped }.Zip(versions).All(static room => room.First.Drawn.Version > room.Second));

        string after = rig.Save();
        rig.Rebuild();
        Assert.AreEqual(after, rig.Save(), "Another build of everything changes nothing.");
    }
}
