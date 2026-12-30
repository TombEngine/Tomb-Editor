using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using System.Text;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using RectTransformation = TombLib.Utils.RectTransformation;
using static TombEditor.Tests.ExtensionHosting.SectorEditRig;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// Extensions add faces without collision to sectors: the level is the same as after the work of the editor itself, all of an edit is one step, and each extension has only its own.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class AddedFaceEditsTests
{
    private const string Extension = "test.test";

    [TestMethod]
    public void AnEditGivesTheGroupsThatTheEditorWouldMake()
    {
        using var rig = new SectorEditRig();
        using var byHand = new SectorEditRig();
        AddedFaces faces = CreateHill() with { IsSmooth = false };

        faces = faces with { Faces = [faces.Faces[0] with { Texture = PickedTexture.FromRectangle(rig.File, 64, 0, 64, 64) }, .. faces.Faces.Skip(1)] };

        LevelEditOutcome outcome = rig.Apply(Change(rig, Flat, LevelFace.Floor, faces));
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(0, outcome.MissingFaces.Count);

        AddedFaceGroup made = rig.Hall.GetSector(Flat).Looks.AddedFaces.Single();
        var texture = new TombLib.Utils.TextureArea { Texture = byHand.Texture, TexCoord0 = new Vector2(64, 64), TexCoord1 = new Vector2(64, 0), TexCoord2 = new Vector2(128, 0), TexCoord3 = new Vector2(128, 0) };

        byHand.Hall.GetSector(Flat).Looks.AddFaces(new AddedFaceGroup(made.ExtensionId, new AddedFaceTarget(SectorFace.Floor),
            [new(0, 0), new(0, 1024), new(1024, 1024), new(1024, 0), new(512, 512) { OffsetX = 10, OffsetY = 300, OffsetZ = -20, Color = new Vector3(1.0f, 0.5f, 0.25f) }],
            [new(0, 1, 4), new(1, 2, 4), new(2, 3, 4), new(3, 0, 4)],
            [texture, default, default, default]) { ExtensionName = made.ExtensionName, CoversFace = true, IsSmooth = false });
        byHand.Hall.Rebuild(relight: false);

        Assert.AreEqual(byHand.Base.Save(), rig.Base.Save());
        Assert.AreEqual(ShowAdded(byHand.Hall), ShowAdded(rig.Hall));
        Assert.AreEqual(4, rig.Hall.Added!.Faces.Count);
        Assert.IsTrue(rig.Base.Workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void OneStepTakesEverythingBack_AndDoesItAgain()
    {
        using var rig = new SectorEditRig();
        EditorUndoManager undo = rig.Base.Workspace.Undo;

        rig.Apply(Change(rig, Slope, LevelFace.Floor, CreateHill()));
        string before = Show(rig);

        LevelEditOutcome outcome = rig.Apply(
            rig.Change(Flat) with { Floor = new SurfaceChange { Heights = new CornerHeights(Click) }, Textures = [new FaceTexture(LevelFace.Floor, PickedTexture.FromRectangle(rig.File, 0, 0, 32, 32))] },
            Change(rig, Flat, LevelFace.Floor, CreateHill()),
            Change(rig, Slope, LevelFace.Floor, null),
            Change(rig, Pillar, LevelFace.Wall(SectorSide.North, WallPart.BelowFloor), CreateHill()),
            new ChangeObject(rig.Base.IdOf(rig.Base.Wolf)) { Ocb = 5 });

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        string after = Show(rig);

        for (int i = 0; i < 2; i++)
        {
            undo.Undo();
            AssertSame(before, Show(rig), "undone");
            undo.Redo();
            AssertSame(after, Show(rig), "done again");
        }

        undo.Undo();
        undo.Undo();
        Assert.IsFalse(undo.UndoPossible);
        Assert.IsNull(rig.Hall.Added);
    }

    [TestMethod]
    public void WhatWasReadCanBeWrittenAgain_AndIsNoChange()
    {
        using var rig = new SectorEditRig();
        LevelFace[] places = [LevelFace.Floor, LevelFace.Ceiling, LevelFace.Wall(SectorSide.West, WallPart.BelowFloor)];
        AddedFaces hill = CreateHill();

        hill = hill with { IsLitByRoom = false, Faces = [.. hill.Faces.Select(face => face with { Texture = PickedTexture.FromRectangle(rig.File, 0, 0, 64, 64) with { Blend = "Additive", IsDoubleSided = true } })] };
        rig.Apply([.. places.Select(face => Change(rig, Pillar, face, hill))]);

        RoomAddedFaces read = Read(rig);
        Assert.AreEqual(rig.Base.Extension.Revision, read.Revision);
        CollectionAssert.AreEquivalent(places, read.Sectors.Select(static sector => sector.Face).ToArray());
        Assert.IsTrue(read.Sectors.All(static sector => sector is { IsOwn: true, IsShown: true, Extension: "Test", X: 3, Z: 7 }));

        // A picture that is smaller now does not keep an extension from changing something else.
        typeof(TombLib.Utils.Texture).GetProperty(nameof(TombLib.Utils.Texture.Image))!.SetValue(rig.Texture, TombLib.Utils.ImageC.CreateNew(16, 16));
        rig.Base.Workspace.Document.MarkSaved();

        LevelEditOutcome outcome = rig.Apply([.. read.Sectors.Select(sector => Change(rig, Pillar, sector.Face, sector.Faces))]);
        Assert.AreEqual(OutcomeKind.Unchanged, outcome.Kind, outcome.Reason);
        Assert.IsFalse(rig.Base.Workspace.Document.HasUnsavedChanges);

        AddedFaces first = read.Sectors[0].Faces;
        outcome = rig.Apply(Change(rig, Pillar, read.Sectors[0].Face, first with { Corners = [first.Corners[0] with { OffsetY = 7 }, .. first.Corners.Skip(1)] }));
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(3, Read(rig).Sectors.Count);
        Assert.AreEqual(7, Read(rig).Sectors[0].Faces.Corners[0].OffsetY);
    }

    [TestMethod]
    public void AnExtensionChangesOnlyItsOwn()
    {
        using var rig = new SectorEditRig();

        Apply("Rubble", CreateHill());
        Apply("Dunes", CreateHill() with { CoversFace = false });
        Assert.AreEqual(2, rig.Hall.GetSector(Flat).Looks.AddedFaces.Length);

        SectorAddedFaces[] seen = [.. ReadAs("Dunes").Sectors];
        CollectionAssert.AreEqual(new[] { ("Rubble", false), ("Dunes", true) }, seen.Select(static sector => (sector.Extension, sector.IsOwn)).ToArray());

        AddedFaceHit[] drawn = [.. rig.Base.Services.GetForExtension<IOpenLevel>("Dunes").ReadDrawnAsync(rig.Base.IdOf(rig.Hall)).Result!.Faces.Select(static face => face.Added).OfType<AddedFaceHit>()];
        CollectionAssert.AreEquivalent(new[] { ("Rubble", false), ("Dunes", true) }, drawn.Select(static face => (face.Extension, face.IsOwn)).Distinct().ToArray());

        Apply("Dunes", null);
        Assert.AreEqual("Rubble", ReadAs("Dunes").Sectors.Single().Extension);
        Assert.IsTrue(ReadAs("Rubble").Sectors.Single().IsOwn);

        rig.Base.Workspace.Undo.Undo();
        Assert.AreEqual(2, ReadAs("Rubble").Sectors.Count);

        RoomAddedFaces ReadAs(string extension)
            => rig.Base.Services.GetForExtension<ILevelAddedFaces>(extension).ReadAsync(rig.Base.IdOf(rig.Hall)).Result!;

        void Apply(string extension, AddedFaces? faces)
        {
            LevelEditOutcome outcome = rig.Base.Services.GetForExtension<ILevelEdits>(extension).ApplyAsync(new LevelEdit(extension, [Change(rig, Flat, LevelFace.Floor, faces)])).Result;
            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        }
    }

    [TestMethod]
    public void AnExtensionFindsEachOfItsSets_AndChangesOneAlone()
    {
        using var rig = new SectorEditRig();
        ExtensionData seed = ExtensionData.FromText(2, "seed 7");

        LevelEditOutcome outcome = rig.Apply(
            Change(rig, Flat, LevelFace.Floor, CreateHill()) with { Set = "Ground" },
            Change(rig, Flat, LevelFace.Floor, CreateHill() with { CoversFace = false, Data = seed }) with { Set = "Stones" },
            Change(rig, Flat, LevelFace.Floor, CreateHill() with { CoversFace = false }) with { Set = "stones" },
            Change(rig, Flat, LevelFace.Floor, CreateHill() with { CoversFace = false }));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        AssertSets("Ground", "Stones", "stones", "");
        Assert.AreEqual(16, rig.Hall.Added!.Faces.Count);

        AddedFaces stones = Read(rig).Sectors[1].Faces;
        Assert.AreEqual(seed, stones.Data);
        Assert.AreEqual(OutcomeKind.Unchanged, rig.Apply(Change(rig, Flat, LevelFace.Floor, stones) with { Set = "Stones" }).Kind);
        Assert.AreEqual(OutcomeKind.Unchanged, rig.Apply(Change(rig, Flat, LevelFace.Floor, null) with { Set = "Rubble" }).Kind);

        string before = Show(rig);
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(Change(rig, Flat, LevelFace.Floor, stones with { Data = ExtensionData.FromText(2, "seed 8") }) with { Set = "Stones" }).Kind, "The data alone is a change.");
        Assert.AreEqual("seed 8", Read(rig).Sectors[1].Faces.Data!.ReadText());
        AssertSets("Ground", "Stones", "stones", "");

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(Change(rig, Flat, LevelFace.Floor, null)).Kind);
        AssertSets("Ground", "Stones", "stones");

        rig.Base.Workspace.Undo.Undo();
        rig.Base.Workspace.Undo.Undo();
        AssertSame(before, Show(rig), "undone");

        void AssertSets(params string[] names)
            => CollectionAssert.AreEqual(names, Read(rig).Sectors.Select(static sector => sector.Set).ToArray());
    }

    // What an extension wrote about a direction is wrong once the room is turned, and the turn says how.
    [TestMethod]
    public void TheTurnGoesAlongWithTheData()
    {
        using var rig = new SectorEditRig();
        var direction = new Vector3(3, 5, 7);
        AddedFaces hill = CreateHill() with { Data = ExtensionData.FromText(1, "3 5 7") };

        hill = hill with { Corners = [.. hill.Corners.Take(4), hill.Corners[4] with { OffsetX = 3, OffsetY = 5, OffsetZ = 7 }] };
        rig.Apply(Change(rig, Flat, LevelFace.Floor, hill), Change(rig, Pillar, LevelFace.Wall(SectorSide.West, WallPart.BelowFloor), hill));

        Room room = rig.Hall;
        RoomTransforms transforms = rig.Base.Workspace.Get<RoomTransforms>();

        foreach ((RectTransformation change, SetTurn turn) in new[]
        {
            (new RectTransformation { QuadrantRotation = 1 }, new SetTurn(1, false)), (new RectTransformation { MirrorX = true }, new SetTurn(3, true)),
            (new RectTransformation { MirrorX = true, QuadrantRotation = 2 }, new SetTurn(3, false)), (new RectTransformation { QuadrantRotation = 1 }, new SetTurn(0, false)),
            (new RectTransformation { MirrorX = true, QuadrantRotation = 3 }, new SetTurn(3, true))
        })
        {
            room = transforms.Transform([room], change, static _ => true)![0];
            SectorAddedFaces[] read = [.. rig.Base.Services.GetForExtension<ILevelAddedFaces>().ReadAsync(rig.Base.IdOf(room)).Result!.Sectors];

            Assert.AreEqual(2, read.Length);

            foreach (AddedFaces faces in read.Select(static sector => sector.Faces))
            {
                AddedCorner corner = faces.Corners[4];

                Assert.AreEqual((turn, "3 5 7"), (faces.Turn, faces.Data!.ReadText()));
                Assert.AreEqual(new Vector3(corner.OffsetX, corner.OffsetY, corner.OffsetZ), turn.Apply(direction));
            }
        }

        // A small change keeps it, and a new set begins anew.
        RoomId id = rig.Base.IdOf(room);
        SectorAddedFaces floor = Read(id).Single(static sector => sector.Face == LevelFace.Floor);
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ChangeAddedFaces(id, floor.X, floor.Z, floor.Face, floor.Faces with { IsSmooth = false })).Kind);
        Assert.AreEqual(new SetTurn(3, true), Read(id).Single(static sector => sector.Face == LevelFace.Floor).Faces.Turn);
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ChangeAddedFaces(id, floor.X, floor.Z, floor.Face, hill)).Kind);
        Assert.AreEqual(default, Read(id).Single(static sector => sector.Face == LevelFace.Floor).Faces.Turn);
        Assert.AreEqual(OutcomeKind.Unchanged, rig.Apply(new ChangeAddedFaces(id, floor.X, floor.Z, floor.Face, hill with { Turn = new SetTurn(-4, false) })).Kind);

        IReadOnlyList<SectorAddedFaces> Read(RoomId room)
            => rig.Base.Services.GetForExtension<ILevelAddedFaces>().ReadAsync(room).Result!.Sectors;
    }

    // A tool names the half under the mouse, also of a floor that is only folded.
    [TestMethod]
    public void AHalfOfAFoldMeansTheWhole()
    {
        using var rig = new SectorEditRig();
        using var whole = new SectorEditRig();

        whole.Apply(Change(whole, Saddle, LevelFace.Floor, CreateHill()));

        foreach (LevelFace half in GetHalves(rig))
        {
            LevelEditOutcome outcome = rig.Apply(Change(rig, Saddle, half, CreateHill()));

            Assert.AreEqual((OutcomeKind.Done, 0), (outcome.Kind, outcome.MissingFaces.Count), outcome.Reason);
            AssertSame(Show(whole), Show(rig), half.ToString());
            Assert.AreEqual(LevelFace.Floor, Read(rig).Sectors.Single().Face);
            Assert.AreEqual(OutcomeKind.Done, rig.Apply(Change(rig, Saddle, half, null)).Kind);
            Assert.IsNull(rig.Hall.Added);
        }

        // The shape of the edit counts, not the one of before.
        LevelChange flat = rig.Change(Saddle) with { Floor = new SurfaceChange { Heights = new CornerHeights(0) } };
        LevelChange folded = rig.Change(Flat) with { Floor = new SurfaceChange { Heights = new CornerHeights(Click, 0, 0, 0), Fold = SurfaceFold.SouthWestToNorthEast } };

        Assert.AreEqual(OutcomeKind.Refused, rig.Apply(flat, Change(rig, Saddle, GetHalves(rig)[0], CreateHill())).Kind);
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(folded, Change(rig, Flat, LevelFace.FloorHalf(SectorCorner.NorthWest), CreateHill())).Kind);
    }

    // The upper room meets the ceiling with one half, so the other half is all that is drawn of a ceiling that is flat.
    [TestMethod]
    public void AHalfBesideAPortalCanBeNamedAsItIsDrawn()
    {
        using var rig = new SectorEditRig();
        Room above = rig.Level.Rooms[3] = new Room(rig.Level, 20, 20, Vector3.One, "Above") { Position = rig.Hall.Position + new VectorInt3(0, SectorEditRig.Height, 0) };

        rig.Hall.AddObject(rig.Level, new PortalInstance(new RectangleInt2(Flat.X, Flat.Y, Flat.X, Flat.Y), PortalDirection.Ceiling, above));
        above.GetSector(Flat).Floor.SetHeight(SectorEdge.XnZp, 2 * Click);
        rig.Rebuild();

        DrawnFace drawn = rig.Base.Extension.ReadDrawnAsync(rig.Base.IdOf(rig.Hall)).Result!.Faces.Single(static face => (face.X, face.Z) == (Flat.X, Flat.Y) && face.Face.Kind == LevelFaceKind.Ceiling);
        AddedFaces triangle = CreateTriangle(new(0, 1024), new(0, 0), new(1024, 1024));

        Assert.AreEqual(LevelFace.CeilingHalf(SectorCorner.NorthWest), drawn.Face);

        LevelEditOutcome outcome = rig.Apply(Change(rig, Flat, drawn.Face, triangle));
        Assert.AreEqual((OutcomeKind.Done, 0), (outcome.Kind, outcome.MissingFaces.Count), outcome.Reason);
        Assert.AreEqual(1, rig.Hall.Added!.Faces.Count);

        outcome = rig.Apply(Change(rig, Flat, LevelFace.CeilingHalf(SectorCorner.SouthEast), triangle));
        Assert.AreEqual(OutcomeKind.Refused, outcome.Kind, "The open half.");
    }

    [TestMethod]
    public void EachHalfOfADiagonalStepHasItsOwn()
    {
        using var rig = new SectorEditRig();
        AddedFaces northWest = CreateTriangle(new(0, 0), new(0, 1024), new(1024, 1024));
        AddedFaces southEast = CreateTriangle(new(0, 0), new(1024, 1024), new(1024, 0));
        LevelFace main = LevelFace.FloorHalf(SectorCorner.NorthWest);
        LevelFace step = LevelFace.FloorHalf(SectorCorner.SouthEast);

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(Change(rig, FloorStep, main, northWest), Change(rig, FloorStep, step, southEast)).Kind);
        CollectionAssert.AreEqual(new[] { main, step }, Read(rig).Sectors.Select(static sector => sector.Face).ToArray());
        Assert.AreEqual(2, rig.Hall.Added!.Faces.Count);

        // Without the step both rest under the name of the floor, and come back with it.
        SurfaceChange stepped = Copy(rig.Base.IdOf(rig.Hall), rig.Read(FloorStep)).Floor!;
        LevelEditOutcome outcome = rig.Apply(rig.Change(FloorStep) with { Floor = new SurfaceChange { Heights = new CornerHeights(0), Diagonal = SectorCorner.None } });
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.IsTrue(Read(rig).Sectors.All(static sector => sector.Face == LevelFace.Floor && !sector.IsShown));
        Assert.AreEqual(0, rig.Hall.Added!.Faces.Count);

        outcome = rig.Apply(rig.Change(FloorStep) with { Floor = stepped });
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(2, rig.Hall.Added!.Faces.Count);

        // The shape of the same edit counts.
        outcome = rig.Apply(rig.Change(FloorStep) with { Floor = new SurfaceChange { Heights = new CornerHeights(0), Diagonal = SectorCorner.None } }, Change(rig, FloorStep, LevelFace.Floor, null));
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.IsNull(rig.Hall.Added, "The name of the floor means the halves that rest.");

        outcome = rig.Apply(rig.Change(FloorStep) with { Floor = stepped }, Change(rig, FloorStep, main, northWest));
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(main, Read(rig).Sectors.Single().Face);

        Assert.AreEqual(OutcomeKind.Unchanged, rig.Apply(Change(rig, FloorStep, LevelFace.Floor, null)).Kind, "A half that is shown has its own name.");
    }

    [TestMethod]
    public void AFaceThatTheSectorDoesNotHaveIsLeftOut()
    {
        using var rig = new SectorEditRig();
        LevelFace wall = LevelFace.Wall(SectorSide.North, WallPart.BelowFloor);
        string before = Show(rig);

        LevelEditOutcome outcome = rig.Apply(Change(rig, Flat, wall, CreateHill()), Change(rig, Wall, LevelFace.Floor, CreateHill()));

        Assert.AreEqual(OutcomeKind.Unchanged, outcome.Kind);
        CollectionAssert.AreEqual(new[] { (Flat, wall), (Wall, LevelFace.Floor) }, outcome.MissingFaces.Select(static face => (new VectorInt2(face.X, face.Z), face.Face)).ToArray());
        AssertSame(before, Show(rig), "Nothing changed.");
        Assert.IsFalse(rig.Base.Workspace.Document.HasUnsavedChanges);

        // The edit itself makes the wall.
        outcome = rig.Apply(rig.Change(Flat) with { Floor = new SurfaceChange { Heights = new CornerHeights(Click) } }, Change(rig, Flat, wall, CreateHill()));
        Assert.AreEqual((OutcomeKind.Done, 0), (outcome.Kind, outcome.MissingFaces.Count));

        // The edit itself takes the wall away: what was there stays and rests.
        outcome = rig.Apply(rig.Change(Flat) with { Floor = new SurfaceChange { Heights = new CornerHeights(0) } }, Change(rig, Flat, wall, CreateHill() with { IsSmooth = false }), Change(rig, Slope, LevelFace.Floor, CreateHill()));
        Assert.AreEqual((OutcomeKind.Done, wall), (outcome.Kind, outcome.MissingFaces.Single().Face));

        SectorAddedFaces resting = Read(rig).Sectors.Single(static sector => sector.X == Flat.X);
        Assert.IsTrue(resting is { IsShown: false, Faces.IsSmooth: true });
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(Change(rig, Flat, wall, null)).Kind, "What rests can be removed.");
    }

    [TestMethod]
    public void OneWrongChange_AndNothingIsDone()
    {
        using var rig = new SectorEditRig();
        AddedFaces hill = CreateHill();
        PickedTexture picture = PickedTexture.FromRectangle(rig.File, 0, 0, 64, 64);
        LevelFace half = LevelFace.FloorHalf(SectorCorner.NorthWest);

        (string Name, LevelChange[] Changes, string Reason)[] wrong =
        [
            ("outside", [Change(rig, new VectorInt2(20, 0), LevelFace.Floor, hill)], "The room has 20 by 20 sectors, and this one is outside of it."),
            ("outside, nothing to do", [Change(rig, new VectorInt2(0, -1), LevelFace.Floor, null)], "The room has 20 by 20 sectors, and this one is outside of it."),
            ("room gone", [new ChangeAddedFaces(RoomId.CreateNew(), 1, 1, LevelFace.Floor, hill)], "The level does not have this room any more."),
            ("twice", [Change(rig, Flat, LevelFace.Floor, hill), Change(rig, Flat, LevelFace.Floor, null)], "The added faces of a face are changed twice."),
            ("whole of a step", [Change(rig, FloorStep, LevelFace.Floor, hill)], "The surface has a diagonal step, so added faces belong to one of its halves."),
            ("half of a whole", [Change(rig, Flat, half, hill)], "The surface has no such half, because it is flat or its diagonal goes the other way."),
            ("half of another fold", [Change(rig, Saddle, GetOtherHalf(rig), hill)], "The surface has no such half, because it is flat or its diagonal goes the other way."),
            ("half of another step", [Change(rig, FloorStep, LevelFace.FloorHalf(SectorCorner.NorthEast), hill)], "The surface has no such half, because it is flat or its diagonal goes the other way."),
            ("halves of a fold", [.. GetHalves(rig).Select(name => Change(rig, Saddle, name, hill))], "Both halves of a folded floor or ceiling have their added faces together, and these are changed twice."),
            ("a set twice", [Change(rig, Flat, LevelFace.Floor, hill) with { Set = "Stones" }, Change(rig, Flat, LevelFace.Floor, hill), Change(rig, Flat, LevelFace.Floor, null) with { Set = "Stones" }], "The added faces of a face are changed twice."),
            ("long name", [Change(rig, Flat, LevelFace.Floor, hill) with { Set = new string('a', 65) }], "The name of a set of added faces can have 64 characters."),
            ("long name, nothing to do", [Change(rig, Flat, LevelFace.Floor, null) with { Set = new string('a', 65) }], "The name of a set of added faces can have 64 characters."),
            ("much data", [Change(rig, Flat, LevelFace.Floor, hill with { Data = new ExtensionData(1, new byte[(64 * 1024) + 1]) })], "What an extension keeps with a set of added faces can be up to 64 KB large."),
            ("too many corners", [Change(rig, Flat, LevelFace.Floor, new AddedFaces(new AddedCorner[4097], []))], "A face of a sector can have 4096 added corners and 4096 added faces."),
            ("too many faces", [Change(rig, Flat, LevelFace.Floor, hill with { Faces = [.. Enumerable.Repeat(hill.Faces[0], 4097)] })], "A face of a sector can have 4096 added corners and 4096 added faces."),
            ("place", [WithCorner(new AddedCorner(1025, 0))], "The place of an added corner has to be from 0 to 1024."),
            ("place below", [WithCorner(new AddedCorner(0, -1))], "The place of an added corner has to be from 0 to 1024."),
            ("place on the other half", [Change(rig, FloorStep, half, CreateTriangle(new(0, 0), new(0, 1024), new(1024, 1023)))], "The place of an added corner is not on the half that it belongs to."),
            ("offset", [WithCorner(new AddedCorner(0, 0) { OffsetZ = -32768 })], "An added corner can be up to 32767 units away from its place in each direction."),
            ("color", [WithCorner(new AddedCorner(0, 0) { Color = new Vector3(1.0f, -0.1f, 1.0f) })], "The color of an added corner has to be of numbers from 0 up."),
            ("color no number", [WithCorner(new AddedCorner(0, 0) { Color = new Vector3(1.0f, float.NaN, 1.0f) })], "The color of an added corner has to be of numbers from 0 up."),
            ("cover of nothing", [Change(rig, Flat, LevelFace.Floor, hill with { Faces = [] })], "Added faces that cover the face of a sector need at least one triangle or quad."),
            ("corner twice", [WithFace(new AddedFace(0, 1, 1))], "An added face has three or four different corners out of the 5 that are given."),
            ("no such corner", [WithFace(new AddedFace(0, 1, 2, 5))], "An added face has three or four different corners out of the 5 that are given."),
            ("corner below", [WithFace(new AddedFace(0, 1, -1))], "An added face has three or four different corners out of the 5 that are given."),
            ("invisible", [WithFace(new AddedFace(0, 1, 2) { Texture = new PickedTexture((string?)null) })], "An added face cannot be invisible."),
            ("no such file", [WithFace(new AddedFace(0, 1, 2) { Texture = picture with { File = "None.png" } })], "The level has no loaded texture 'None.png'."),
            ("outside of the picture", [WithFace(new AddedFace(0, 1, 2) { Texture = picture with { Corner1 = new Vector2(257, 0) } })], "A corner of the texture is outside of the picture, which is 256 by 512 pixels large."),
            ("empty triangle", [WithFace(new AddedFace(0, 1, 2) { Texture = picture with { Corner3 = picture.Corner2 } })], "The part of the texture has no area.")
        ];

        string before = Show(rig);

        foreach ((string name, LevelChange[] changes, string reason) in wrong)
        {
            LevelEditOutcome outcome = rig.Apply([Change(rig, Slope, LevelFace.Floor, hill), .. changes]);

            Assert.AreEqual((OutcomeKind.Refused, reason), (outcome.Kind, outcome.Reason), name);
            Assert.AreEqual(changes.Length, outcome.RefusedChange, name);
            AssertSame(before, Show(rig), name);
        }

        rig.Base.User.IsWindowOpen = true;
        Assert.AreEqual(OutcomeKind.Refused, rig.Apply(Change(rig, Slope, LevelFace.Floor, hill)).Kind);
        AssertSame(before, Show(rig), "busy");
        Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);
        Assert.IsFalse(rig.Base.Workspace.Document.HasUnsavedChanges);

        LevelChange WithCorner(AddedCorner corner)
            => Change(rig, Flat, LevelFace.Floor, hill with { Corners = [corner, .. hill.Corners.Skip(1)] });

        LevelChange WithFace(AddedFace face)
            => Change(rig, Flat, LevelFace.Floor, hill with { Faces = [face] });
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void NewAndResizedRoomsGetThemInTheSameEdit(TRVersion.Game version)
    {
        using var rig = new RoomEditRig(version);
        RoomId made = RoomId.CreateNew();
        RoomId copy = RoomId.CreateNew();
        RoomId cellar = rig.IdOf(rig.Cellar);
        string before = rig.Show();

        rig.Cellar.Properties.Locked = false;

        LevelEditOutcome outcome = rig.Apply(
            new AddRoom(RoomEditRig.From(rig.Hall, 60, 0, 0), 6, 6, 1024) { Id = made },
            new ChangeAddedFaces(made, 4, 4, LevelFace.Floor, CreateHill()),
            new CopyRoom(cellar) { Id = copy },
            new ChangeAddedFaces(copy, 2, 2, LevelFace.Ceiling, CreateHill()),
            new ResizeRoom(cellar, new SectorArea(-2, 0, rig.Cellar.NumXSectors + 2, rig.Cellar.NumZSectors)) { Fill = LevelSectorKind.Floor },
            new ChangeAddedFaces(cellar, 1, 1, LevelFace.Floor, CreateHill()));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(0, outcome.MissingFaces.Count);

        ILevelAddedFaces reader = rig.Base.Services.GetForExtension<ILevelAddedFaces>();
        CollectionAssert.AreEqual(new[] { (4, 4, true), (2, 2, true), (1, 1, true) }, new[] { made, copy, cellar }.Select(room => reader.ReadAsync(room).Result!.Sectors.Single()).Select(static sector => (sector.X, sector.Z, sector.IsShown)).ToArray());

        rig.Undo.Undo();
        AssertSame(before, rig.Show(), "undone");
        Assert.AreEqual(0, reader.ReadAsync(cellar).Result!.Sectors.Count);
        Assert.IsNull(reader.ReadAsync(made).Result);

        rig.Undo.Redo();
        Assert.AreEqual(1, reader.ReadAsync(cellar).Result!.Sectors.Count);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AStrokeIsOneStep_AndACancelTakesItBack(bool isCancelled)
    {
        using var rig = new SectorEditRig();
        string before = Show(rig);
        var stroke = new GuidedStroke(rig.Base);

        for (short height = 1; height < 6; height++)
        {
            AddedFaces hill = CreateHill(height * 50);
            Assert.AreEqual(OutcomeKind.Done, stroke.Apply(Change(rig, Flat, LevelFace.Floor, hill), Change(rig, Slope, LevelFace.Floor, hill)).Kind);
        }

        string after = Show(rig);

        if (isCancelled)
        {
            stroke.Strokes.CancelAll();
            stroke.End();
            AssertSame(before, Show(rig), "cancelled");
            Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);
            return;
        }

        stroke.End();
        rig.Base.Workspace.Undo.Undo();
        AssertSame(before, Show(rig), "undone");
        Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);
        rig.Base.Workspace.Undo.Redo();
        AssertSame(after, Show(rig), "done again");
    }

    [TestMethod]
    public void TheUserRemovesThemFromTheSelectedRooms_AlsoWhatRests()
    {
        using var rig = new SectorEditRig();
        var states = ActivatorUtilities.CreateInstance<InteractiveCommandStates>(rig.Base.Services, new SurfaceRig.FakeClipboard());
        var removal = rig.Base.Workspace.Get<AddedFaceRemoval>();
        string without = Show(rig);

        Assert.IsFalse(states.IsVisible("RemoveAddedFaces"));
        removal.RemoveFromSelectedRooms();
        Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);

        foreach (string extension in new[] { "Rubble", "Dunes" })
        {
            LevelEditOutcome outcome = rig.Base.Services.GetForExtension<ILevelEdits>(extension).ApplyAsync(new LevelEdit("Edit",
                [Change(rig, Flat, LevelFace.Floor, CreateHill()), new ChangeAddedFaces(rig.Base.IdOf(rig.Next), 3, 3, LevelFace.Floor, CreateHill())])).Result;

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        }

        rig.Hall.GetSector(Flat).Looks.AddFaces(new AddedFaceGroup(Extension, new AddedFaceTarget(SectorFace.Floor, SurfaceHalf.Step), [], []));
        rig.Hall.Rebuild(relight: false);
        string before = Show(rig);

        Assert.IsTrue(states.IsVisible("RemoveAddedFaces"));
        removal.RemoveFromSelectedRooms();
        Assert.IsFalse(states.IsVisible("RemoveAddedFaces"));
        Assert.IsNull(rig.Hall.Added);
        Assert.AreEqual(2, rig.Next.GetSector(new VectorInt2(3, 3)).Looks.AddedFaces.Length, "The room is not selected.");

        rig.Base.Workspace.Undo.Undo();
        AssertSame(before, Show(rig), "undone");

        rig.Base.Workspace.Selection.SelectRooms([rig.Hall, rig.Next]);
        removal.RemoveFromSelectedRooms();
        AssertSame(without, Show(rig), "All are gone.");
    }

    // The edit itself takes the face away, and nothing was on it before.
    [TestMethod]
    public void FacesThatWereMissing_LeaveNothingToRemove()
    {
        using var rig = new SectorEditRig();
        var states = ActivatorUtilities.CreateInstance<InteractiveCommandStates>(rig.Base.Services, new SurfaceRig.FakeClipboard());
        LevelFace wall = LevelFace.Wall(SectorSide.North, WallPart.BelowFloor);

        LevelEditOutcome outcome = rig.Apply(rig.Change(Slope) with { Floor = new SurfaceChange { Heights = new CornerHeights(0) } }, Change(rig, Flat, wall, CreateHill()));

        Assert.AreEqual((OutcomeKind.Done, wall), (outcome.Kind, outcome.MissingFaces.Single().Face));
        Assert.IsNull(rig.Hall.Added);
        Assert.IsFalse(states.IsVisible("RemoveAddedFaces"));
    }

    [TestMethod]
    public void ACornerHasItsLight_HoweverItIsMade()
    {
        Assert.AreEqual(new AddedCorner(512, 256), new AddedCorner { Along = 512, Up = 256 });
        Assert.AreEqual(Vector3.One, new AddedCorner { Along = 512, Up = 256 }.Color);
    }

    [TestMethod]
    public void AnEditOfAnotherLevelDoesNotReachThisOne_AndACancelledReadGivesNothing()
    {
        using var rig = new SectorEditRig();
        ILevelAddedFaces reader = rig.Base.Services.GetForExtension<ILevelAddedFaces>();

        Assert.IsTrue(reader.ReadAsync(rig.Base.IdOf(rig.Hall), new CancellationToken(true)).IsCanceled);
        Assert.IsNull(reader.ReadAsync(RoomId.CreateNew()).Result);

        LevelEditOutcome outcome = rig.Base.Apply(new LevelEdit("Late", [Change(rig, Flat, LevelFace.Floor, CreateHill())]) { ExpectedRevision = rig.Base.Extension.Revision - 1 });
        Assert.AreEqual(OutcomeKind.Refused, outcome.Kind);
        Assert.IsNull(rig.Hall.Added);
    }

    private static ChangeAddedFaces Change(SectorEditRig rig, VectorInt2 sector, LevelFace face, AddedFaces? faces)
        => new(rig.Base.IdOf(rig.Hall), sector.X, sector.Y, face, faces);

    private static RoomAddedFaces Read(SectorEditRig rig)
        => rig.Base.Services.GetForExtension<ILevelAddedFaces>().ReadAsync(rig.Base.IdOf(rig.Hall)).Result!;

    private static LevelFace[] GetHalves(SectorEditRig rig)
        => [.. rig.Read(Saddle).Faces.Select(static face => face.Face).Where(static face => face is { Kind: LevelFaceKind.Floor, Half: not SectorCorner.None })];

    private static LevelFace GetOtherHalf(SectorEditRig rig)
        => LevelFace.FloorHalf(GetHalves(rig).Any(static half => half.Half is SectorCorner.NorthWest) ? SectorCorner.NorthEast : SectorCorner.NorthWest);

    // A pyramid on the whole face.
    private static AddedFaces CreateHill(int height = 300) => new(
        [new(0, 0), new(0, 1024), new(1024, 1024), new(1024, 0), new(512, 512) { OffsetX = 10, OffsetY = height, OffsetZ = -20, Color = new Vector3(1.0f, 0.5f, 0.25f) }],
        [new(0, 1, 4), new(1, 2, 4), new(2, 3, 4), new(3, 0, 4)])
    {
        CoversFace = true
    };

    private static AddedFaces CreateTriangle(AddedCorner first, AddedCorner second, AddedCorner third)
        => new([first, second, third], [new(0, 1, 2)]) { CoversFace = true };

    private static string Show(SectorEditRig rig)
        => rig.Show() + string.Join('|', rig.Level.ExistingRooms.Select(ShowAdded)) + rig.Base.Save();

    // What a view draws of them. A list that is there and empty tells of groups that rest.
    private static string ShowAdded(Room room)
    {
        if (room.Added is not { } added)
            return "none";

        var text = new StringBuilder();

        foreach (AddedRoomFace face in added.Faces)
        {
            TombLib.Utils.TextureArea texture = added.TextureOf(face);
            text.Append('|').Append(face.Sector).Append(face.Plain).Append(texture.TexCoord0).Append(texture.TexCoord1).Append(texture.TexCoord2).Append(texture.TexCoord3).Append(texture.BlendMode);

            for (int corner = face.FirstCorner; corner < face.FirstCorner + face.CornerCount; corner++)
                text.Append(added.Corners[corner].Position).Append(added.Corners[corner].Normal).Append(added.Colors[corner]);
        }

        return text.ToString();
    }
}
