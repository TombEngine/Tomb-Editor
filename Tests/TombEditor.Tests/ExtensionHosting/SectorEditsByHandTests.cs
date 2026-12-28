using System.Numerics;
using TombEditor.Commands;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Texturing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Rendering;
using TombLib.Utils;
using static TombEditor.Tests.ExtensionHosting.SectorEditRig;
using SectorCorner = TombEditor.Extensions.SectorCorner;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// An edit of sectors gives the level that the same work by hand gives, saved and drawn, also after an undo and a redo.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SectorEditsByHandTests
{
    private static readonly PickedTexture s_tile = PickedTexture.FromRectangle(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Sand.png"), 64, 128, 64, 32) with { Blend = "Additive", IsDoubleSided = true };

    private static readonly Dictionary<string, (Func<SectorEditRig, IEnumerable<LevelChange>> Edit, Action<SectorEditRig> ByHand)> s_pairs = new()
    {
        ["raise a floor"] = (
            static rig => [rig.Change(Flat) with { Floor = new SurfaceChange { Heights = new CornerHeights(3 * Click) } }],
            static rig => Raise(rig, Flat, 3 * Click)),
        ["raise a corner"] = (
            static rig => [rig.Change(Flat) with { Floor = new SurfaceChange { Heights = new CornerHeights(0, 5 * Click, 0, 0) } }],
            static rig => Raise(rig, Flat, 5 * Click, arrow: ArrowType.CornerNE)),
        ["lower a ceiling"] = (
            static rig => [rig.Change(Flat) with { Ceiling = new SurfaceChange { Heights = new CornerHeights(Height - Click) } }],
            static rig => Raise(rig, Flat, -Click, SectorVerticalPart.WS)),
        ["lower a floor with its splits"] = (
            static rig => [rig.Change(Pillar) with { Floor = new SurfaceChange { Heights = new CornerHeights(5 * Click) } }],
            static rig => Raise(rig, Pillar, -7 * Click)),
        ["move a split"] = (
            static rig => [rig.Change(Pillar) with { Floor = new SurfaceChange { Splits = [new CornerHeights(9 * Click), new CornerHeights(4 * Click, 4 * Click, 6 * Click, 6 * Click)] } }],
            static rig => Raise(rig, Pillar, Click, SectorVerticalPart.Floor2)),
        ["fold"] = (
            static rig => [rig.Change(Saddle) with { Floor = new SurfaceChange { Fold = GetOther(rig.Read(Saddle).Floor.Fold) } }],
            static rig => rig.Base.Workspace.Get<SectorServices>().FlipSplit(rig.Hall, At(Saddle), SectorLayer.Floor)),
        ["walls"] = (
            static rig => new[] { Slope, FloorStep, CeilingStep, DiagonalWall }.Select(sector => rig.Change(sector) with { Kind = LevelSectorKind.Wall }),
            static rig => SetKind(rig, SectorKind.Wall, Slope, FloorStep, CeilingStep, DiagonalWall)),
        ["floors"] = (
            static rig => new[] { Wall, DiagonalWall }.Select(sector => rig.Change(sector) with { Kind = LevelSectorKind.Floor }),
            static rig => SetKind(rig, SectorKind.Floor, Wall, DiagonalWall)),
        ["diagonal walls"] = (
            static rig => new[] { Slope, FloorStep, CeilingStep, Wall, Pillar }.Select(sector => rig.Change(sector) with { Kind = LevelSectorKind.DiagonalWall }),
            static rig =>
            {
                foreach (VectorInt2 sector in new[] { Slope, FloorStep, CeilingStep, Wall, Pillar })
                    SetDiagonal(rig, sector, DiagonalTarget.Wall);
            }),
        ["a step in a floor"] = (
            static rig => [rig.Change(Slope) with { Floor = new SurfaceChange { Diagonal = SectorCorner.SouthEast } }],
            static rig => SetDiagonal(rig, Slope, DiagonalTarget.FloorStep)),
        ["a step in a ceiling"] = (
            static rig => [rig.Change(Slope) with { Ceiling = new SurfaceChange { Diagonal = SectorCorner.NorthWest } }],
            static rig => SetDiagonal(rig, Slope, DiagonalTarget.CeilingStep)),
        ["no step in a floor"] = (
            static rig => [rig.Change(Crossing) with { Floor = new SurfaceChange { Diagonal = SectorCorner.None } }],
            static rig => SetKind(rig, SectorKind.Floor, Crossing)),
        ["flat half"] = (
            static rig => [rig.Change(Crossing) with { Floor = new SurfaceChange { Step = new StepEnds(4 * Click, 4 * Click) } }],
            static rig => rig.Base.Workspace.Get<SectorServices>().JoinHalves(rig.Hall, At(Crossing), SectorLayer.Floor)),
        ["the other half of a step"] = (
            static rig => [rig.Change(Crossing) with { Floor = new SurfaceChange { Heights = new CornerHeights(6 * Click, 6 * Click, 3 * Click, 6 * Click), Step = new StepEnds(7 * Click, 2 * Click) } }],
            static rig => rig.Base.Workspace.Get<SectorServices>().Raise(rig.Hall, At(Crossing), -Click, SectorVerticalPart.QA, false, true, ArrowType.EntireFace)),
        ["flags"] = (
            static rig =>
            [
                rig.Change(Flat) with { Flags = LevelSectorFlags.Death | LevelSectorFlags.ClimbNorth | LevelSectorFlags.NotWalkable | LevelSectorFlags.SolidFloor },
                rig.Change(Pillar) with { Flags = LevelSectorFlags.Death }
            ],
            static rig =>
            {
                var sectors = rig.Base.Workspace.Get<SectorServices>();

                foreach (SectorFlag flag in new[] { SectorFlag.Death, SectorFlag.ClimbNorth, SectorFlag.NotWalkable })
                    sectors.ToggleFlag(rig.Hall, At(Flat), flag);

                sectors.ToggleForceFloorSolid(rig.Hall, At(Flat));
                sectors.ToggleFlag(rig.Hall, At(Pillar), SectorFlag.Box);
            }),
        ["the floor through a door"] = (
            static rig =>
            [
                rig.Change(Door) with { Floor = new SurfaceChange { Heights = new CornerHeights(Click) } },
                new ChangeSector(rig.Base.IdOf(rig.Next), DoorBehind.X, DoorBehind.Y) { Floor = new SurfaceChange { Heights = new CornerHeights(3 * Click) } }
            ],
            static rig => Raise(rig, Door, Click)),
        ["a texture on each face"] = (
            static rig => rig.Read(rig.Hall).Sectors.Select(sector => new ChangeSector(rig.Base.IdOf(rig.Hall), sector.X, sector.Z) { Textures = [.. sector.Faces.Select(static face => new FaceTexture(face.Face, s_tile))] }),
            static rig => Paint(rig, GetTile(rig))),
        ["whole floors"] = (
            static rig => rig.Read(rig.Hall).Sectors.Select(sector => new ChangeSector(rig.Base.IdOf(rig.Hall), sector.X, sector.Z) { Textures = [new FaceTexture(LevelFace.Floor, s_tile)] }),
            static rig => rig.Base.Workspace.Get<FaceTexturing>().TexturizeAll(rig.Hall, new SectorSelection { Region = rig.Hall.LocalArea }, GetTile(rig), SectorFaceType.Floor)),
        ["invisible faces"] = (
            static rig => rig.Read(rig.Hall).Sectors.Select(sector => new ChangeSector(rig.Base.IdOf(rig.Hall), sector.X, sector.Z) { Textures = [.. sector.Faces.Select(static face => new FaceTexture(face.Face, new PickedTexture((string?)null)))] }),
            static rig => Paint(rig, TextureArea.Invisible)),
        ["no textures"] = (
            static rig => rig.Read(rig.Hall).Sectors.Select(sector => new ChangeSector(rig.Base.IdOf(rig.Hall), sector.X, sector.Z) { Textures = [.. sector.Faces.Select(static face => new FaceTexture(face.Face, null))] }),
            static rig => Paint(rig, TextureArea.None)),
        ["stairs with their textures"] = (
            static rig => Enumerable.Range(8, 5).Select(x => rig.Change(new VectorInt2(x, 12)) with
            {
                Floor = new SurfaceChange { Heights = new CornerHeights((x - 7) * Click) },
                Textures = [new FaceTexture(LevelFace.Floor, s_tile), new FaceTexture(LevelFace.Wall(SectorSide.West, WallPart.BelowFloor), s_tile)]
            }),
            static rig =>
            {
                for (int x = 8; x < 13; x++)
                    Raise(rig, new VectorInt2(x, 12), (x - 7) * Click);

                for (int x = 8; x < 13; x++)
                {
                    foreach (SectorFace face in new[] { SectorFace.Floor, SectorFace.Wall_NegativeX_QA })
                        rig.Base.Workspace.Get<FaceTexturing>().ApplyTexture(rig.Hall, new VectorInt2(x, 12), face, GetTile(rig));
                }
            })
    };

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEditIsTheSameAsTheWorkByHand(TRVersion.Game version)
    {
        List<string> failures = [];

        foreach ((string name, var pair) in s_pairs)
        {
            using var edited = new SectorEditRig(version);
            using var worked = new SectorEditRig(version);
            string before = edited.Show();

            Assert.AreEqual(edited.Save(), worked.Save(), "The levels start the same.");

            LevelEditOutcome outcome = edited.Apply([.. pair.Edit(edited)]);
            string saved = edited.Save();
            string after = edited.Show();

            pair.ByHand(worked);
            edited.Base.Workspace.Undo.Undo();

            string undone = edited.Show();
            bool isWhole = !edited.Base.Workspace.Undo.UndoPossible;

            edited.Base.Workspace.Undo.Redo();

            (string What, bool IsRight)[] results =
            [
                ($"applied: {outcome.Kind} {outcome.Reason}", outcome.Kind == LevelEditOutcomeKind.Applied && outcome.MissingFaces.Count == (name == "whole floors" ? edited.Read(edited.Hall).Sectors.Count(static sector => sector.Kind is LevelSectorKind.Border or LevelSectorKind.Wall) : 0)),
                ("changed", before != after),
                ("as by hand", worked.Save() == saved),
                ("undone", before == undone),
                ("one step", isWhole),
                ("done again", after == edited.Show())
            ];

            failures.AddRange(results.Where(static result => !result.IsRight).Select(result => $"{name}: not {result.What}"));
        }

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, failures));
    }

    /// <summary>Raises sectors at and beside a portal, in a room, in the one behind the portal and in its flip room.</summary>
    [TestMethod]
    [DataRow(EditorMode.Geometry)]
    [DataRow(EditorMode.Lighting)]
    public void TheRoomsThatAreBuiltAndLit_AreTheSameAsByHand(EditorMode mode)
    {
        using var edited = CreateFlipped(mode);
        using var worked = CreateFlipped(mode);

        // The number of the room, and the sectors that the work by hand moves with it.
        (int Room, VectorInt2 Sector, (int Room, VectorInt2 Sector)[] Behind, int Rooms)[] places =
        [
            (0, Flat, [], 1),
            (0, new VectorInt2(18, 5), [], 3),
            (0, Door, [(2, DoorBehind)], 3),
            (2, DoorBehind, [], 3),
            (2, new VectorInt2(5, 5), [], 1),
            (3, DoorBehind, [], 3),
            (3, new VectorInt2(5, 5), [], 1)
        ];

        foreach ((int number, VectorInt2 sector, (int Room, VectorInt2 Sector)[] behind, int rooms) in places)
        {
            string place = $"{number} {sector}";
            int[] editedBefore = GetVersions(edited);
            int[] workedBefore = GetVersions(worked);

            LevelEditOutcome outcome = edited.Apply([.. behind.Prepend((number, sector)).Select(target => CreateRaise(edited, target.Item1, target.Item2))]);

            worked.Base.Workspace.Get<SectorServices>().Raise(worked.Level.Rooms[number], At(sector), Click, SectorVerticalPart.QA, smooth: false, oppositeDiagonal: false, ArrowType.EntireFace);

            Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome.Kind, outcome.Reason);
            Assert.AreEqual(rooms, GetBuilt(edited, editedBefore).Length, place);
            CollectionAssert.AreEqual(GetBuilt(worked, workedBefore), GetBuilt(edited, editedBefore), place);
            CollectionAssert.AreEqual(GetWaiting(worked), GetWaiting(edited), place);
            AssertSame(worked.Show(), edited.Show(), place);

            foreach ((Room first, Room second) in worked.Level.ExistingRooms.Zip(edited.Level.ExistingRooms))
                CollectionAssert.AreEqual(first.Drawn.Colors.ToArray(), second.Drawn.Colors.ToArray(), $"{place}: {first}");

            if (mode == EditorMode.Lighting)
                Assert.IsFalse(GetWaiting(edited).Any(static isWaiting => isWaiting), place);
        }

        static SectorEditRig CreateFlipped(EditorMode mode)
        {
            var rig = new SectorEditRig();

            rig.Hall.AddObject(rig.Level, new LightInstance(LightType.Point) { Position = new Vector3(17.5f, 2, 5.5f) * 1024, Color = new Vector3(1, 0.5f, 0.25f), InnerRange = 3, OuterRange = 9 });
            rig.Next.AddObject(rig.Level, new LightInstance(LightType.Point) { Position = new Vector3(3.5f, 2, 3.5f) * 1024, InnerRange = 3, OuterRange = 9 });
            rig.Base.Workspace.Get<FlipRooms>().Make(rig.Next, 1);

            foreach (Room room in rig.Level.ExistingRooms)
                room.Rebuild(relight: true);

            rig.Base.Workspace.Modes.SwitchMode(mode);

            return rig;
        }

        static ChangeSector CreateRaise(SectorEditRig rig, int number, VectorInt2 sector)
        {
            Room room = rig.Level.Rooms[number];

            return new ChangeSector(rig.Base.IdOf(room), sector.X, sector.Y) { Floor = new SurfaceChange { Heights = new CornerHeights(room.GetSector(sector).Floor.Max + Click) } };
        }

        static int[] GetVersions(SectorEditRig rig)
            => [.. rig.Level.ExistingRooms.Select(static room => room.Drawn.Version)];

        static string[] GetBuilt(SectorEditRig rig, int[] before)
            => [.. rig.Level.ExistingRooms.Zip(before).Where(static room => room.First.Drawn.Version != room.Second).Select(static room => room.First.Name)];

        static bool[] GetWaiting(SectorEditRig rig)
            => [.. rig.Level.ExistingRooms.Select(static room => room.PendingRelight)];
    }

    /// <summary>Works at random by hand, and makes a second level the same by an edit from what an extension reads.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(3)]
    [DataRow(4)]
    public void WhatWorkByHandMade_AnEditCanMakeFromWhatWasRead(int seed)
    {
        using var worked = new SectorEditRig();
        using var edited = new SectorEditRig();
        var random = new Random(seed);

        for (int round = 0; round < 60; round++)
        {
            for (int work = 0; work < 6; work++)
                WorkAtRandom(worked, random);

            LevelEditOutcome outcome = edited.Apply(
            [
                .. worked.Read(worked.Hall).Sectors.Select(sector => Copy(edited.Base.IdOf(edited.Hall), sector)),
                .. worked.Read(worked.Next).Sectors.Select(sector => Copy(edited.Base.IdOf(edited.Next), sector))
            ]);

            Assert.AreNotEqual(LevelEditOutcomeKind.Refused, outcome.Kind, $"{round}: {outcome.Reason} {outcome.RefusedChange}");
            Assert.AreEqual(0, outcome.MissingFaces.Count, $"{round}");
            AssertSame(worked.Show(), edited.Show(), round.ToString());
        }

        string last = edited.Show();

        while (edited.Base.Workspace.Undo.UndoPossible)
            edited.Base.Workspace.Undo.Undo();

        while (edited.Base.Workspace.Undo.RedoPossible)
            edited.Base.Workspace.Undo.Redo();

        AssertSame(last, edited.Show(), "undone and done again");
    }

    private static void AssertSame(string expected, string actual, string message)
    {
        foreach ((string First, string Second) line in expected.Split(Environment.NewLine).Zip(actual.Split(Environment.NewLine)))
        {
            foreach ((string First, string Second) part in line.First.Split('|').Zip(line.Second.Split('|')))
                Assert.AreEqual(part.First, part.Second, message);
        }

        Assert.AreEqual(expected.Length, actual.Length, message);
    }

    private static void WorkAtRandom(SectorEditRig rig, Random random)
    {
        var sectors = rig.Base.Workspace.Get<SectorServices>();
        var start = new VectorInt2(random.Next(1, 15), random.Next(1, 15));
        SectorRegion region = new RectangleInt2(start, start + new VectorInt2(random.Next(3), random.Next(3)));
        SectorVerticalPart part = random.Next(2) == 0 ? SectorVerticalPart.QA : SectorVerticalPart.WS;
        int amount = Click * random.Next(1, 4) * (part == SectorVerticalPart.QA ? 1 : -1);

        try
        {
            switch (random.Next(9))
            {
                case 0 or 1 or 2:
                    sectors.Raise(rig.Hall, region, amount, part, random.Next(3) == 0, random.Next(4) == 0, (ArrowType)random.Next(9));
                    break;

                case 3:
                    sectors.Raise(rig.Hall, region, amount, part == SectorVerticalPart.QA ? SectorVerticalPart.Floor2 : SectorVerticalPart.Ceiling2, false, false, ArrowType.EntireFace);
                    break;

                case 4:
                    // The commands for a step make a diagonal wall a floor without putting its halves in order, so it can get a step that the rules for heights would move.
                    bool hasDiagonalWall = region.SectorsWidened().Any(sector => rig.Hall.GetSector(sector).IsDiagonalWall);

                    sectors.SetDiagonal(rig.Hall, region, hasDiagonalWall ? DiagonalTarget.Wall : (DiagonalTarget)random.Next(3));
                    break;

                case 5:
                    sectors.SetKind(rig.Hall, region, (SectorKind)random.Next(3));
                    break;

                case 6:
                    sectors.ToggleFlag(rig.Hall, region, (SectorFlag)random.Next(10));
                    break;

                case 7:
                    sectors.Raise(rig.Hall, new RectangleInt2(19, 4, 19, 6), amount, part, false, false, ArrowType.EntireFace);
                    break;

                default:
                    SectorFaceType type = random.Next(3) switch { 0 => SectorFaceType.Floor, 1 => SectorFaceType.Ceiling, _ => SectorFaceType.Wall };
                    rig.Base.Workspace.Get<FaceTexturing>().TexturizeAll(rig.Hall, new SectorSelection { Region = region }, GetTile(rig), type);
                    break;
            }
        }
        catch (CommandRefusedException)
        { }
    }

    private static SectorRegion At(VectorInt2 sector)
        => new RectangleInt2(sector, sector);

    private static SurfaceFold GetOther(SurfaceFold fold)
        => fold == SurfaceFold.SouthWestToNorthEast ? SurfaceFold.NorthWestToSouthEast : SurfaceFold.SouthWestToNorthEast;

    private static void Raise(SectorEditRig rig, VectorInt2 sector, int amount, SectorVerticalPart part = SectorVerticalPart.QA, ArrowType arrow = ArrowType.EntireFace)
        => rig.Base.Workspace.Get<SectorServices>().Raise(rig.Hall, At(sector), amount, part, smooth: false, oppositeDiagonal: false, arrow);

    private static void SetKind(SectorEditRig rig, SectorKind kind, params VectorInt2[] sectors)
        => sectors.ToList().ForEach(sector => rig.Base.Workspace.Get<SectorServices>().SetKind(rig.Hall, At(sector), kind));

    private static void SetDiagonal(SectorEditRig rig, VectorInt2 sector, DiagonalTarget target)
        => rig.Base.Workspace.Get<SectorServices>().SetDiagonal(rig.Hall, At(sector), target);

    private static TextureArea GetTile(SectorEditRig rig)
        => TextureAreas.FromRectangle(rig.Texture, new Rectangle2(64, 128, 128, 160), 0, false, BlendMode.Additive, true);

    // The brush on every face of the hall.
    private static void Paint(SectorEditRig rig, TextureArea texture)
    {
        rig.Base.Workspace.Modes.SelectTool(new EditorTool { TextureUVFixer = true });

        foreach (RoomFace face in rig.Hall.Drawn.SortedFaces.ToList())
        {
            if (face.Id.TryGetSector(out SectorFaceIdentity place))
                rig.Base.Workspace.Get<FaceTexturing>().ApplyTexture(rig.Hall, place.Position, place.Face, texture);
        }
    }
}
