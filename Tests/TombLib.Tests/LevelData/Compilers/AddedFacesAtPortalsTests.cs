using System.Collections.Immutable;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The light of added faces where rooms meet. The faces of the sectors have the light that they have in a level without added faces, and the edge of a face of a sector has the same light all along,
/// divided by added faces or not. Inside of the face the light goes over into the other room as on its edge.
/// </summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class AddedFacesAtPortalsTests
{
    private const int Size = AddedFaceCorner.PlaceSize;

    // The levels with portals of every kind, and one with many lights.
    private static readonly string[] s_levels = ["Water", "WallPortals", "FloorPortals", "FlipRooms", "Portals", "Effects", "Lights"];

    // Whatever extensions add to the faces, and do not cover, the faces themselves stay as they are, in flipped rooms and at water too.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AddedFacesChangeNoLightOfTheFacesOfTheSectors(TRVersion.Game version)
    {
        int compared = 0;

        foreach (string name in s_levels)
        {
            (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CompileLevels.Build(name, version), level =>
            {
                var random = new RandomAddedFaces(name.Length);

                AddToAll(level, random, static group => Copy(group, group.Corners, coversFace: false));
            });

            compared += AssertPlainFacesAreTheSame(plain, added, name);
        }

        Assert.IsTrue(compared > 1000, $"{compared} faces");
    }

    // All faces are divided and no plain one is left, so some of the ends are in no face any more.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ALevelOfDividedFacesHasTheLightOfThePlainOneAlongItsEdges(TRVersion.Game version)
    {
        int compared = 0;

        foreach (string name in s_levels)
        {
            (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CompileLevels.Build(name, version), level =>
            {
                var random = new RandomAddedFaces(name.Length);

                // The product of two colors is another gray than that of their grays.
                bool hasColor = level.Settings.Engine.Lights.HasColor;

                AddToAll(level, random, group => Copy(group,
                    [.. group.Corners.Select(corner => new AddedFaceCorner(corner.Along, corner.Up) { Color = hasColor ? corner.Color : new Vector3(corner.Color.X) })], coversFace: true));
            });

            compared += AssertLight(plain, added, name, isInside: false);
        }

        Assert.IsTrue(compared > 5000, $"{compared} corners");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEdgeThatOnlyOneRoomDivides_HasOneLight(TRVersion.Game version)
    {
        (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CreateRooms(version), static level => level.Rooms[0]!.Sectors[4, 2].Looks.AddFaces(Grid(Vector3.One)));

        AssertPlainFacesAreTheSame(plain, added, "One side");
        Assert.AreEqual(16 * 4, AssertLight(plain, added, "One side", isInside: true));

        // The ambient light is the only one, so the matched light is the same at both ends.
        (Vector3 Position, Vector3 Light)[] edge = [.. added.AddedFacesOf(0).SelectMany(static face => face).Where(static corner => corner.Position is { X: 5120.0f, Y: 0.0f }).Distinct()];

        Assert.AreEqual(5, edge.Length);
        Assert.IsTrue(edge[0].Light.X is > 0.26f and < 0.99f, $"{edge[0]}: The light of both rooms.");
        Assert.IsTrue(edge.All(corner => Vector3.Distance(corner.Light, edge[0].Light) < 1e-5f), string.Join(' ', edge));

        // The light goes over into the room along the whole width.
        Assert.IsTrue(LightAlong(z: 2560.0f).Zip(LightAlong(z: 2048.0f)).All(pair => Vector3.Distance(pair.First, pair.Second) <= added.Step), string.Join(' ', LightAlong(z: 2560.0f)));
        Assert.IsTrue(LightAlong(z: 2560.0f)[1].X > LightAlong(z: 2560.0f)[3].X);
        Assert.IsTrue(added.AssertPreview() > 40, "The view shows the light of the portal too.");

        Vector3[] LightAlong(float z)
            => [.. added.AddedFacesOf(0).SelectMany(static face => face).Where(corner => corner.Position.Z == z).Distinct().OrderByDescending(static corner => corner.Position.X).Select(static corner => corner.Light)];
    }

    // The faces of both rooms lie at the same place, on a grate for example.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AFloorPortalThatBothRoomsDivide_HasOneLight(TRVersion.Game version)
    {
        (LightOfLevel plain, LightOfLevel added) = CompileTwice(CreateLevel, static level =>
        {
            level.Rooms[0]!.Sectors[2, 2].Looks.AddFaces(Grid(Vector3.One, target: SectorFace.Ceiling));
            level.Rooms[1]!.Sectors[2, 2].Looks.AddFaces(Grid(Vector3.One));
        });

        AssertPlainFacesAreTheSame(plain, added, "Floor portal");
        Assert.AreEqual(2 * 16 * 4, AssertLight(plain, added, "Floor portal", isInside: true));

        Vector3[] lights = [.. new[] { 0, 1 }.SelectMany(room => added.AddedFacesOf(room)).SelectMany(static face => face).Select(static corner => corner.Light)];

        Assert.IsTrue(lights[0].X is > 0.26f and < 0.99f, $"{lights[0]}: The light of both rooms.");
        Assert.IsTrue(lights.All(light => Vector3.Distance(light, lights[0]) <= added.Step), string.Join(' ', lights.Distinct()));

        Level CreateLevel() => CompileLevels.Build(static builder =>
        {
            RoomBuilder lower = builder.AddRoom("B", 5, 5);
            RoomBuilder upper = builder.AddRoom("A", 5, 5, new VectorInt3(0, Room.DefaultHeight, 0));
            lower.Room.Properties.AmbientLight = Vector3.One;
            upper.Room.Properties.AmbientLight = new Vector3(0.25f);

            upper.Portal(new RectangleInt2(1, 1, 3, 3), PortalDirection.Floor, lower.Room, PortalOpacity.TraversableFaces);

            foreach (PortalInstance portal in lower.Room.Portals)
                portal.Opacity = PortalOpacity.TraversableFaces;
        }, version);
    }

    // A bump with colors of its own at the portal, whose corners inside do not lie on the floor.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ABumpWithItsOwnColor_FollowsTheLightOfThePortal(TRVersion.Game version)
    {
        (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CreateRooms(version), static level =>
        {
            AddedFaceGroup grid = Grid(new Vector3(0.5f));

            level.Rooms[0]!.Sectors[4, 2].Looks.AddFaces(new AddedFaceGroup(grid.ExtensionId, grid.Target,
                [.. grid.Corners.Select(static corner => corner with { OffsetY = (short)(corner is { Along: 512, Up: 512 } ? 128 : 0) })], grid.Faces) { CoversFace = true });
        });

        AssertPlainFacesAreTheSame(plain, added, "Bump");
        Assert.AreEqual((12 * 4) + (8 * 3), AssertLight(plain, added, "Bump", isInside: true), "The bump has eight triangles.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AwayFromThePortal_TheLightStaysAsItIs(TRVersion.Game version)
    {
        (Vector3 Position, Vector3 Light)[][] alone = Compile(hasPortal: false);
        (Vector3 Position, Vector3 Light)[][] beside = Compile(hasPortal: true);

        Assert.AreEqual(3 * 16, alone.Length);
        Assert.IsTrue(alone.SelectMany(static face => face).DistinctBy(static corner => corner.Light).Count() > 3);

        for (int face = 0; face < alone.Length; face++)
            CollectionAssert.AreEqual(alone[face], beside[face]);

        (Vector3 Position, Vector3 Light)[][] Compile(bool hasPortal)
        {
            Level level = CompileLevels.Build(builder =>
            {
                RoomBuilder first = AddRoom(builder, "A", 6, new VectorInt3(0, 0, 0), 0.25f);
                RoomBuilder second = AddRoom(builder, "B", 6, new VectorInt3(4, 0, 0), 1.0f);

                first.Add(new LightInstance(LightType.Point) { Position = new Vector3(2300.0f, 700.0f, 2700.0f), Color = new Vector3(0.9f), Intensity = 0.8f, InnerRange = 1.0f, OuterRange = 5.0f });

                if (hasPortal)
                    first.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, second.Room);
            }, version);

            // There is a sector between these and the portal.
            for (int z = 1; z < 4; z++)
                level.Rooms[0]!.Sectors[3, z].Looks.AddFaces(Grid(new Vector3(0.7f)));

            level.Rooms[0]!.BuildGeometry();

            return new LightOfLevel(level).AddedFacesOf(0);
        }
    }

    // The side of a block that looks away from the sun has only the ambient light, which both rooms have. The floor loses light of the sun at the portal, and the side has none to lose.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, false)]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TR5, false)]
    [DataRow(TRVersion.Game.TombEngine, false)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void ASideThatLooksAwayFromTheSun_KeepsItsLightBesideADarkRoom(TRVersion.Game version, bool isLitRoomFirst)
    {
        var sun = new LightInstance(LightType.Sun) { Position = new Vector3(2560.0f, 1024.0f, 2560.0f), RotationX = -40.0f, RotationY = 90.0f, Intensity = 0.9f, IsObstructedByRoomGeometry = false };

        AssertShadowStays(version, sun, isLitRoomFirst);
    }

    // The top of the block is outside of the cone, whose light falls on all four corners of the sector.
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ACornerOutsideOfTheConeOfASpot_KeepsItsLightBesideADarkRoom(TRVersion.Game version)
    {
        var spot = new LightInstance(LightType.Spot)
        {
            Position = new Vector3(3072.0f, 1024.0f, 2560.0f),
            RotationX = -90.0f,
            Intensity = 1.5f,
            InnerAngle = 65.0f,
            OuterAngle = 66.0f,
            InnerRange = 10.0f,
            OuterRange = 20.0f,
            IsObstructedByRoomGeometry = false
        };

        AssertShadowStays(version, spot, isLitRoomFirst: false);
    }

    // The spot lights the middle of the sector only, and the light of the other room comes in at its edges. TombEngine takes any light, so nothing else would stop the sum of both.
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ABrightSpotBesideABrightRoom_IsNotBrighterThanBothLights(TRVersion.Game version)
    {
        var spot = new LightInstance(LightType.Spot)
        {
            Position = new Vector3(4608.0f, 1024.0f, 2560.0f),
            RotationX = -90.0f,
            Intensity = 1.0f,
            InnerAngle = 22.0f,
            OuterAngle = 25.0f,
            InnerRange = 10.0f,
            OuterRange = 20.0f,
            IsObstructedByRoomGeometry = false
        };

        Vector3[] own = AssertBetweenOwnLightAndFace(() => CreateLitRooms(version, spot, 0.25f, 1.0f, isLitRoomFirst: false), static room => room.Sectors[4, 2].Looks.AddFaces(Grid(Vector3.One)), room: 1);

        Assert.IsTrue(own.Any(static light => light.X > 1.2f) && own.Any(static light => light.X < 0.3f), string.Join(' ', own.Distinct()));
    }

    // A grate that has its texture on the upper side only. What hangs below it, away from its edges, is no part of it.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void FacesOnAFaceWithoutATexture_ChangeNoLightOfTheRoomBehindThePortal(TRVersion.Game version)
    {
        (LightOfLevel plain, LightOfLevel added) = CompileTwice(CreateLevel, static level =>
        {
            TextureArea texture = level.Rooms[1]!.Sectors[3, 3].GetFaceTexture(SectorFace.Floor);

            level.Rooms[0]!.Sectors[3, 3].Looks.AddFaces(new AddedFaceGroup("test.leaf", new AddedFaceTarget(SectorFace.Ceiling),
                [new(256, 256) { OffsetY = -20 }, new(768, 256) { OffsetY = -20 }, new(768, 768) { OffsetY = -20 }, new(256, 768) { OffsetY = -20 }], [new(0, 1, 2, 3)], [texture]));
        });

        Assert.AreEqual(1, added.AddedFacesOf(0).Length);
        AssertPlainFacesAreTheSame(plain, added, "Grate");

        Level CreateLevel()
        {
            Level level = CompileLevels.Build(static builder =>
            {
                RoomBuilder lower = builder.AddRoom("B", 7, 7);
                RoomBuilder upper = builder.AddRoom("A", 7, 7, new VectorInt3(0, Room.DefaultHeight, 0));
                lower.Room.Properties.AmbientLight = Vector3.One;
                upper.Room.Properties.AmbientLight = new Vector3(0.25f);

                upper.Portal(new RectangleInt2(1, 1, 5, 5), PortalDirection.Floor, lower.Room, PortalOpacity.TraversableFaces);

                foreach (PortalInstance portal in lower.Room.Portals)
                    portal.Opacity = PortalOpacity.TraversableFaces;
            }, version);

            foreach (Sector sector in level.Rooms[0]!.Sectors)
            {
                sector.SetFaceTexture(SectorFace.Ceiling, TextureArea.None);
                sector.SetFaceTexture(SectorFace.Ceiling_Triangle2, TextureArea.None);
            }

            level.Rooms[0]!.BuildGeometry();

            return level;
        }
    }

    // The lower wall does not reach the portal in the ceiling, so its ends say nothing about the light that comes from there. The floor below both is open or not.
    [TestMethod]
    [DataRow(TRVersion.Game.TR5, 1, false)]
    [DataRow(TRVersion.Game.TR5, 2, true)]
    [DataRow(TRVersion.Game.TombEngine, 1, false)]
    [DataRow(TRVersion.Game.TombEngine, 2, false)]
    [DataRow(TRVersion.Game.TombEngine, 1, true)]
    [DataRow(TRVersion.Game.TombEngine, 2, true)]
    public void ACommonCornerOfWallsOfDifferentHeights_FollowsTheLightOfThePortal(TRVersion.Game version, int lowerWall, bool isFloorOpen)
    {
        const int Walls = 2;

        (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CreateWalls(version, lowerWall, isCeilingOpen: true, isFloorOpen), level => DivideWalls(level.Rooms[Walls]!, lowerWall));
        var corners = new List<(Vector3 Position, Vector3 Light, Vector3 LightOfWall)>();

        foreach ((int number, WrittenAddedFace face) in added.WrittenAddedOf(Walls).Index())
        {
            for (int i = 0; i < face.CornerCount; i++)
            {
                AddedRoomCorner corner = face.CornerOf(i);

                if (IsCommonCornerOfWalls(corner.Position))
                    corners.Add((corner.Position, added.LightOf(Walls, number, corner), plain.LightOfFace(Walls, corner)));
            }
        }

        Assert.AreEqual(3, corners.DistinctBy(static corner => corner.Position).Count());

        foreach (var place in corners.GroupBy(static corner => corner.Position))
        {
            Vector3 light = place.First().Light;

            Assert.AreEqual(1, place.Select(static corner => corner.Light).Distinct().Count(), $"{place.Key}: {string.Join(' ', place)}");
            Assert.IsTrue(light.X > 0.25f + added.Step, $"{place.Key}: The light of a portal reaches {light}.");
            Assert.IsTrue(place.Any(corner => Vector3.Distance(corner.LightOfWall, light) <= 2.0f * added.Step), $"{place.Key}: {string.Join(' ', place)}");
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ACommonCornerOfSmoothWallsOfDifferentHeights_IsOneVertexWithOneNormal(bool isCeilingOpen)
    {
        Level level = CreateWalls(TRVersion.Game.TombEngine, lowerWall: 1, isCeilingOpen, isFloorOpen: false);
        Room room = level.Rooms[2]!;
        DivideWalls(room, lowerWall: 1);
        room.BuildGeometry();

        TombEngineRoom written = CompiledRooms.Of(level).TombEngine(room);

        var places = written.Polygons.SelectMany(static polygon => polygon.Indices.Zip(polygon.Normals, static (index, normal) => (Index: index, Normal: normal)))
            .Where(corner => IsCommonCornerOfWalls(written.Vertices[corner.Index].Position * new Vector3(1.0f, -1.0f, 1.0f)))
            .GroupBy(corner => written.Vertices[corner.Index].Position)
            .ToArray();

        Assert.AreEqual(3, places.Length);

        foreach (var place in places)
            Assert.AreEqual(1, place.Distinct().Count(), $"{place.Key}: {string.Join(' ', place.Distinct())}");
    }

    // The two rooms behind the wall end at the same place, where the light of all three is blended. Next to it only two are.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void WhereThreeRoomsMeet_TheEdgesRunToTheSameLight(TRVersion.Game version)
    {
        (LightOfLevel plain, LightOfLevel added) = CompileTwice(CreateLevel, static level =>
        {
            level.Rooms[0]!.Sectors[4, 2].Looks.AddFaces(Grid(Vector3.One));
            level.Rooms[0]!.Sectors[4, 3].Looks.AddFaces(Grid(Vector3.One));
            level.Rooms[1]!.Sectors[1, 2].Looks.AddFaces(Grid(Vector3.One));
        });

        AssertPlainFacesAreTheSame(plain, added, "Three rooms");
        Assert.AreEqual(3 * 16 * 4, AssertLight(plain, added, "Three rooms", isInside: true));

        Vector3[] lights = [.. added.AddedFacesOf(0).SelectMany(static face => face).Where(static corner => corner.Position is { X: 5120.0f, Y: 0.0f }).Select(static corner => corner.Light).Distinct()];
        Assert.IsTrue(lights.Length > 2, $"The light changes toward the place: {string.Join(' ', lights)}");

        Level CreateLevel() => CompileLevels.Build(static builder =>
        {
            RoomBuilder first = AddRoom(builder, "A", 6, new VectorInt3(0, 0, 0), 0.25f);
            RoomBuilder second = AddRoom(builder, "B", 4, new VectorInt3(4, 0, 0), 1.0f);
            RoomBuilder third = AddRoom(builder, "C", 4, new VectorInt3(4, 0, 2), 0.6f);

            first.Portal(new RectangleInt2(5, 1, 5, 2), PortalDirection.WallPositiveX, second.Room);
            first.Portal(new RectangleInt2(5, 3, 5, 4), PortalDirection.WallPositiveX, third.Room);
        }, version);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void CornersThatTheRoomDoesNotLight_KeepTheirColorAtAPortal(TRVersion.Game version)
    {
        foreach (bool covers in new[] { false, true })
        {
            (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CreateRooms(version), level =>
            {
                AddedFaceGroup grid = Grid(new Vector3(0.5f), covers);

                for (int z = 1; z < 5; z++)
                    level.Rooms[0]!.Sectors[4, z].Looks.AddFaces(new AddedFaceGroup("test.unlit", grid.Target, grid.Corners, grid.Faces) { IsLitByRoom = false, CoversFace = covers });
            });

            Vector3[] lights = [.. added.AddedFacesOf(0).SelectMany(static face => face).Select(static corner => corner.Light)];

            Assert.AreEqual(4 * 16 * 4, lights.Length);
            Assert.IsTrue(lights.All(static light => Vector3.Distance(light, new Vector3(0.5f)) < 0.01f), string.Join(' ', lights.Distinct()));

            // A floor that is not there cannot give its light to the other room.
            if (!covers)
                AssertPlainFacesAreTheSame(plain, added, "Unlit");
        }
    }

    // The groups go over the middle of the edges only. The floor behind the portal has its light from the ends all the same, and the file has no vertex for them.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEndThatNoFaceHas_StillGivesItsLight(TRVersion.Game version)
    {
        AddedFaceGroup cross = new("test.cross", new AddedFaceTarget(SectorFace.Floor), [new(256, Size), new(768, Size), new(Size, 768), new(Size, 256), new(768, 0), new(256, 0), new(0, 256), new(0, 768)],
            [new(0, 1, 2, 7), new(7, 2, 3, 6), new(6, 3, 4, 5)]) { CoversFace = true };

        (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CreateRooms(version), level =>
        {
            for (int x = 1; x < 5; x++)
            {
                for (int z = 1; z < 5; z++)
                    level.Rooms[0]!.Sectors[x, z].Looks.AddFaces(cross);
            }
        });

        AssertPlainFacesAreTheSame(plain, added, "Missing ends");
        Assert.IsTrue(AssertLight(plain, added, "Missing ends", isInside: true) > 100);

        Assert.IsTrue(plain.VerticesOf(0).Contains(new Vector3(5120.0f, 0.0f, 3072.0f)));
        Assert.IsFalse(added.VerticesOf(0).Contains(new Vector3(5120.0f, 0.0f, 3072.0f)));
    }

    // A face that only has another texture has the corners of the face that it covers. No face of the sectors is left at the portal, or only one that nobody sees.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, false)]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TR5, false)]
    [DataRow(TRVersion.Game.TombEngine, false)]
    [DataRow(TRVersion.Game.TR1, true)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TR5, true)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void WholeFacesInPlaceOfTheFloor_HaveItsLight(TRVersion.Game version, bool isFloorInvisible)
    {
        (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CreateRooms(version), level =>
        {
            for (int x = 1; x < 5; x++)
            {
                for (int z = 1; z < 5; z++)
                {
                    Sector sector = level.Rooms[0]!.Sectors[x, z];
                    TextureArea texture = sector.GetFaceTexture(SectorFace.Floor);

                    if (isFloorInvisible)
                        sector.SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);

                    sector.Looks.AddFaces(WholeFace(SectorFace.Floor, texture, coversFace: !isFloorInvisible));
                }
            }
        });

        AssertPlainFacesAreTheSame(plain, added, "Whole faces");

        Vector3[] lights = [.. added.AddedFacesOf(0).SelectMany(static face => face).Where(static corner => corner.Position is { X: 5120.0f, Y: 0.0f }).Select(static corner => corner.Light).Distinct()];

        Assert.AreEqual(1, lights.Length);
        Assert.IsTrue(lights[0].X is > 0.26f and < 0.99f, $"{lights[0]}: The light of both rooms.");
    }

    // Some of the faces are whole and others are divided, so the vertices of a room come from both. Their order decides the light where several rooms meet.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void WholeAndDividedFacesBesideEachOther_AreShownWithTheLightOfTheFile(TRVersion.Game version)
    {
        foreach (string name in s_levels)
        {
            _ = CompileTwice(() => CompileLevels.Build(name, version), level =>
            {
                var random = new Random(name.Length);

                foreach (Sector sector in level.ExistingRooms.SelectMany(static room => room.Sectors.Cast<Sector>()))
                {
                    foreach (SectorFace face in Enum.GetValues<SectorFace>())
                    {
                        if (AddedFaceTarget.IsValid(face, null) && random.Next(4) is > 0 and int kind)
                            sector.Looks.AddFaces(kind == 1 ? Grid(Vector3.One, target: face) : WholeFace(face, TextureArea.None, coversFace: true));
                    }
                }
            });
        }
    }

    private static AddedFaceGroup WholeFace(SectorFace face, TextureArea texture, bool coversFace)
    {
        AddedFacePolygon square = face == SectorFace.Ceiling ? new(0, 1, 2, 3) : new(3, 2, 1, 0);

        return new AddedFaceGroup("test.whole", new AddedFaceTarget(face), [new(0, 0), new(Size, 0), new(Size, Size), new(0, Size)], [square], texture == TextureArea.None ? [] : [texture])
        {
            CoversFace = coversFace
        };
    }

    private static Level CreateRooms(TRVersion.Game version)
    {
        Level level = CompileLevels.Build(static builder =>
        {
            RoomBuilder first = AddRoom(builder, "A", 6, new VectorInt3(0, 0, 0), 0.25f);
            RoomBuilder second = AddRoom(builder, "B", 6, new VectorInt3(4, 0, 0), 1.0f);

            first.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, second.Room);
        }, version);

        // The other versions have no such option.
        level.Settings.Room32BitLighting = version == TRVersion.Game.TRNG;

        return level;
    }

    private static RoomBuilder AddRoom(LevelBuilder builder, string name, int depth, VectorInt3 position, float ambientLight)
    {
        RoomBuilder room = builder.AddRoom(name, 6, depth, position);
        room.Room.Properties.AmbientLight = new Vector3(ambientLight);

        return room;
    }

    private static AddedFaceGroup Grid(Vector3 color, bool coversFace = true, SectorFace target = SectorFace.Floor)
    {
        ImmutableArray<AddedFaceCorner> corners = [.. from up in Enumerable.Range(0, 5) from along in Enumerable.Range(0, 5) select new AddedFaceCorner((ushort)(along * 256), (ushort)(up * 256)) { Color = color }];

        ImmutableArray<AddedFacePolygon> faces = [.. from up in Enumerable.Range(0, 4) from along in Enumerable.Range(0, 4) let lower = (up * 5) + along
            select target == SectorFace.Ceiling
                ? new AddedFacePolygon((ushort)lower, (ushort)(lower + 1), (ushort)(lower + 6), (ushort)(lower + 5))
                : new AddedFacePolygon((ushort)(lower + 5), (ushort)(lower + 6), (ushort)(lower + 1), (ushort)lower)];

        return new AddedFaceGroup("test.grid", new AddedFaceTarget(target), corners, faces) { CoversFace = coversFace };
    }

    // Two walls side by side, 1024 and 2048 high. The room behind the ceiling of the higher one is bright, and so is the one below the floor.
    private static Level CreateWalls(TRVersion.Game version, int lowerWall, bool isCeilingOpen, bool isFloorOpen) => CompileLevels.Build(builder =>
    {
        RoomBuilder above = builder.AddRoom("Above", 5, 5, new VectorInt3(0, 2 * Size, 0));
        RoomBuilder below = builder.AddRoom("Below", 5, 5, new VectorInt3(0, -Size, 0), ceiling: Size);
        RoomBuilder walls = builder.AddRoom("Walls", 5, 5, ceiling: 2 * Size);

        above.Room.Properties.AmbientLight = Vector3.One;
        below.Room.Properties.AmbientLight = Vector3.One;
        walls.Room.Properties.AmbientLight = new Vector3(0.25f);
        walls.Ceiling(new RectangleInt2(1, lowerWall, 3, lowerWall), Size);

        int higherWall = 3 - lowerWall;

        if (isCeilingOpen)
            walls.Portal(new RectangleInt2(1, higherWall, 3, higherWall), PortalDirection.Ceiling, above.Room);

        if (isFloorOpen)
            walls.Portal(new RectangleInt2(1, 1, 3, 3), PortalDirection.Floor, below.Room);
    }, version);

    // Both walls have corners at each 256 units of the height, which stand out from them except at the lower and the upper edge.
    private static void DivideWalls(Room room, int lowerWall)
    {
        const int Step = Size / 4;

        for (int z = 1; z <= 2; z++)
        {
            int rows = z == lowerWall ? 4 : 8;

            ImmutableArray<AddedFaceCorner> corners = [.. from up in Enumerable.Range(0, rows + 1) from along in Enumerable.Range(0, 5)
                select new AddedFaceCorner((ushort)(along * Step), (ushort)(up * Size / rows))
                {
                    OffsetX = (short)(up == 0 || up == rows ? 0 : 20 + (up * 53 % 60) + (along % 4 == 0 ? 0 : ((along * 71) + z) % 50))
                }];

            ImmutableArray<AddedFacePolygon> faces = [.. from up in Enumerable.Range(0, rows) from along in Enumerable.Range(0, 4) let lower = (up * 5) + along
                select new AddedFacePolygon((ushort)(lower + 5), (ushort)(lower + 6), (ushort)(lower + 1), (ushort)lower)];

            room.Sectors[0, z].Looks.AddFaces(new AddedFaceGroup("test.wall", new AddedFaceTarget(SectorFace.Wall_PositiveX_Middle), corners, faces) { CoversFace = true });
        }
    }

    private static bool IsCommonCornerOfWalls(Vector3 position)
        => position is { X: > Size and < Size + 200.0f, Y: > 0.0f and < Size, Z: 2.0f * Size };

    // The light is in the room whose portal is on the sectors with an X of 4.
    private static Level CreateLitRooms(TRVersion.Game version, LightInstance light, float ambientLight, float ambientLightBeside, bool isLitRoomFirst) => CompileLevels.Build(builder =>
    {
        RoomBuilder? beside = isLitRoomFirst ? null : AddBeside();
        RoomBuilder lit = AddRoom(builder, "Lit", 6, default, ambientLight);
        beside ??= AddBeside();

        lit.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, beside.Room);
        lit.Add((LightInstance)light.Clone());

        RoomBuilder AddBeside()
            => AddRoom(builder, "Beside", 6, new VectorInt3(4, 0, 0), ambientLightBeside);
    }, version);

    // Both rooms have the same ambient light, and a block stands at the portal.
    private static void AssertShadowStays(TRVersion.Game version, LightInstance light, bool isLitRoomFirst)
    {
        const float AmbientLight = 0.3f;

        Vector3[] own = AssertBetweenOwnLightAndFace(() => CreateLitRooms(version, light, AmbientLight, AmbientLight, isLitRoomFirst), static room => room.Sectors[4, 2].Looks.AddFaces(Block()), room: isLitRoomFirst ? 0 : 1);

        Assert.IsTrue(own.Any(static corner => corner.X < AmbientLight + 0.02f) && own.Any(static corner => corner.X > 0.7f), $"Light and shadow: {string.Join(' ', own.Distinct())}");
    }

    // Each corner of the added faces has a light between the one that it has when the rooms do not blend theirs, and the one of the face of the sector at its place. The first of both are returned.
    private static Vector3[] AssertBetweenOwnLightAndFace(Func<Level> create, Action<Room> addFaces, int room)
    {
        (LightOfLevel plain, LightOfLevel added) = CompileTwice(create, level => addFaces(level.Rooms[room]!));

        (_, LightOfLevel alone) = CompileTwice(create, level =>
        {
            addFaces(level.Rooms[room]!);

            foreach (Room separate in level.ExistingRooms)
                separate.Properties.LightInterpolationMode = RoomLightInterpolationMode.NoInterpolate;
        });

        var own = new List<Vector3>();

        foreach ((int number, WrittenAddedFace face) in added.WrittenAddedOf(room).Index())
        {
            for (int i = 0; i < face.CornerCount; i++)
            {
                AddedRoomCorner corner = face.CornerOf(i);
                Vector3 ownLight = alone.LightOf(room, number, corner);
                Vector3 lightOfFace = plain.LightOfFace(room, corner);
                Vector3 light = added.LightOf(room, number, corner);

                Assert.IsTrue(light.X >= float.Min(ownLight.X, lightOfFace.X) - added.Step && light.X <= float.Max(ownLight.X, lightOfFace.X) + added.Step,
                    $"{corner.Position}: {light}, its own is {ownLight}, that of the face is {lightOfFace}");

                own.Add(ownLight);
            }
        }

        return [.. own];
    }

    private static AddedFaceGroup Block()
    {
        AddedFaceGroup grid = Grid(Vector3.One);

        return new AddedFaceGroup(grid.ExtensionId, grid.Target,
            [.. grid.Corners.Select(static corner => corner with { OffsetY = (short)(corner is { Along: > 0 and < Size, Up: > 0 and < Size } ? 300 : 0) })], grid.Faces) { CoversFace = true, IsSmooth = false };
    }

    private static AddedFaceGroup Copy(AddedFaceGroup group, ImmutableArray<AddedFaceCorner> corners, bool coversFace)
        => new(group.ExtensionId, group.Target, corners, group.Faces) { Name = group.Name, CoversFace = coversFace, IsLitByRoom = group.IsLitByRoom || coversFace, IsSmooth = group.IsSmooth };

    private static void AddToAll(Level level, RandomAddedFaces random, Func<AddedFaceGroup, AddedFaceGroup> change)
    {
        foreach (Sector sector in level.ExistingRooms.SelectMany(static room => room.Sectors.Cast<Sector>()))
        {
            random.Fill(sector, []);

            foreach (AddedFaceGroup group in sector.Looks.AddedFaces)
                sector.Looks.AddFaces(change(group));
        }
    }

    private static (LightOfLevel Plain, LightOfLevel Added) CompileTwice(Func<Level> create, Action<Level> addFaces)
    {
        Level plain = create();
        Level added = create();
        addFaces(added);

        foreach (Room room in added.ExistingRooms)
            room.BuildGeometry();

        var light = new LightOfLevel(added);
        light.AssertPreview();

        return (new LightOfLevel(plain), light);
    }

    private static int AssertPlainFacesAreTheSame(LightOfLevel plain, LightOfLevel added, string name)
    {
        int compared = 0;

        for (int room = 0; room < plain.RoomCount; room++)
        {
            foreach ((RoomFace face, (Vector3 Position, Vector3 Light)[] corners) in added.PlainFacesOf(room))
            {
                CollectionAssert.AreEqual(plain.PlainFacesOf(room)[face], corners, $"{name}, room {room}, {face.Id}: {string.Join(' ', plain.PlainFacesOf(room)[face])} / {string.Join(' ', corners)}");
                compared++;
            }
        }

        return compared;
    }

    // A corner on an edge has the light that the level without added faces has at this place of the edge, times its own color. In a room with ambient light only, one inside of the face has it too.
    private static int AssertLight(LightOfLevel plain, LightOfLevel added, string name, bool isInside)
    {
        int compared = 0;

        for (int room = 0; room < plain.RoomCount; room++)
        {
            Dictionary<RoomFace, (Vector3 Position, Vector3 Light)[]> plainFaces = plain.PlainFacesOf(room);
            IReadOnlyList<(Vector3 Position, Vector3 Light)[]> addedFaces = added.AddedFacesOf(room);

            foreach ((int number, WrittenAddedFace face) in added.WrittenAddedOf(room).Index())
            {
                for (int i = 0; i < face.CornerCount; i++)
                {
                    AddedRoomCorner corner = face.CornerOf(i);

                    if ((!corner.IsOnBorder && !isInside) || !plainFaces.TryGetValue(corner.Place.Face, out (Vector3 Position, Vector3 Light)[]? ends))
                        continue;

                    Vector3 expected = Vector3.Zero;
                    bool isTooBright = false;

                    for (int vertex = 0; vertex < 3; vertex++)
                    {
                        if (corner.Place.Weights[vertex] == 0.0f)
                            continue;

                        Vector3 light = added.LightAt(room, ends, corner.Place.FirstVertex + vertex);
                        expected += corner.Place.Weights[vertex] * light;
                        isTooBright |= float.Max(light.X, float.Max(light.Y, light.Z)) >= added.BrightestLight;
                    }

                    // The file has less light at the end than there is.
                    if (isTooBright)
                        continue;

                    expected *= corner.OwnColor;

                    Vector3 position = added.PositionOf(room, corner.Position);
                    Vector3 actual = addedFaces[number].First(there => there.Position == position).Light;

                    Assert.IsTrue(Vector3.Abs(expected - actual) is var off && float.Max(off.X, float.Max(off.Y, off.Z)) <= added.Step, $"{name}, room {room}, {face.Face.Plain} {corner.Position}: {expected} / {actual}");
                    compared++;
                }
            }
        }

        return compared;
    }

    /// <summary>The faces of the rooms of a compiled level with the light of each corner.</summary>
    private sealed class LightOfLevel
    {
        private readonly Room[] _rooms;
        private readonly CompiledRooms _compiled;
        private readonly LevelSettings _settings;
        private readonly Dictionary<RoomFace, (Vector3 Position, Vector3 Light)[]>?[] _plainFaces;
        private readonly (Vector3 Position, Vector3 Light)[][]?[] _addedFaces;

        public LightOfLevel(Level level)
        {
            _settings = level.Settings;
            _compiled = CompiledRooms.Of(level);

            // Two rooms are higher than the numbers of the classic files reach.
            _rooms = [.. level.ExistingRooms.Where(room => level.IsTombEngine || room.Drawn.Positions.All(position => ClassicRoomGeometryRules.Instance.HasPlace(room, position)))];
            _plainFaces = new Dictionary<RoomFace, (Vector3, Vector3)[]>?[_rooms.Length];
            _addedFaces = new (Vector3, Vector3)[][]?[_rooms.Length];
        }

        public int RoomCount => _rooms.Length;

        /// <summary>Checks that the light that a view of the level shows on the faces is the one that was compiled.</summary>
        /// <returns>The number of corners of added faces that the light of a portal changes.</returns>
        public int AssertPreview()
        {
            if (_rooms.Length == 0)
                return 0;

            var preview = PortalLight.For(_rooms[0].Level);
            int changed = 0;

            for (int room = 0; room < _rooms.Length; room++)
            {
                AssertPreviewOfPlainFaces(preview, room);

                if (_rooms[room].Added is not { } added)
                    continue;

                IReadOnlyList<Vector3> shown = preview.GetAddedColors(_rooms[room]);
                (Vector3 Position, Vector3 Light)[][] written = AddedFacesOf(room);

                foreach ((int number, WrittenAddedFace face) in WrittenAddedOf(room).Index())
                {
                    for (int i = 0; i < face.CornerCount; i++)
                    {
                        Vector3 light = shown[face.Face.FirstCorner + i];
                        Vector3 position = PositionOf(room, face.PositionOf(i));

                        Vector3 expected = InFile(light);

                        Assert.IsTrue(written[number].Where(corner => corner.Position == position).Any(corner => IsNear(corner.Light, expected)),
                            $"{_rooms[room].Name}, {face.Face.Plain}, {face.CornerOf(i).Position}: {light} is shown, {string.Join(' ', written[number])} is written.");

                        if (light != added.Colors[face.Face.FirstCorner + i])
                            changed++;
                    }
                }
            }

            return changed;
        }

        private void AssertPreviewOfPlainFaces(PortalLight preview, int room)
        {
            RoomFaces faces = _rooms[room].Plain;
            IReadOnlyList<Vector3> shown = preview.GetColors(_rooms[room]);

            foreach ((RoomFace face, (Vector3 Position, Vector3 Light)[] corners) in PlainFacesOf(room))
            {
                for (int number = 0; number < faces.CornerCount(face); number++)
                {
                    int vertex = faces.Corner(face, number);
                    Vector3 position = PositionOf(room, faces.Positions[vertex]);

                    Assert.IsTrue(corners.Where(corner => corner.Position == position).Any(corner => IsNear(corner.Light, InFile(shown[vertex]))),
                        $"{_rooms[room].Name}, {face.Id}, {faces.Positions[vertex]}: {shown[vertex]} is shown, {string.Join(' ', corners)} is written.");
                }
            }
        }

        // The view shows the light of a corner that no portal changes as it is, and the file has a limit and sometimes only grays.
        private Vector3 InFile(Vector3 light)
        {
            if (_settings.GameVersion == TRVersion.Game.TombEngine)
                return light;

            var rules = ClassicShadeColorRules.For(_settings);

            return rules.ToLight(rules.FromLight(light));
        }

        private bool IsNear(Vector3 first, Vector3 second)
        {
            Vector3 off = Vector3.Abs(first - second);

            return float.Max(off.X, float.Max(off.Y, off.Z)) <= Step;
        }

        /// <summary>Gets how much the light of a corner can be off: the classic files have few steps.</summary>
        public float Step => 1.01f / StepsToNormal;

        /// <summary>Gets the brightest light that the file has.</summary>
        public float BrightestLight => _settings.GameVersion == TRVersion.Game.TombEngine ? float.PositiveInfinity : 2.0f - (1.0f / StepsToNormal);

        // The steps up to normal brightness. A grayscale is rounded down twice, and TombEngine has no steps.
        private float StepsToNormal => _settings.GameVersion switch
        {
            TRVersion.Game.TR1 => 60.0f,
            TRVersion.Game.TR5 or TRVersion.Game.TRNG => 128.0f,
            TRVersion.Game.TombEngine => 1e5f,
            _ => 16.0f
        };

        public IEnumerable<Vector3> VerticesOf(int room)
            => _settings.GameVersion == TRVersion.Game.TombEngine ? _compiled.TombEngine(_rooms[room]).Vertices.Select(static vertex => vertex.Position) : _compiled.Classic(_rooms[room]).Vertices.Select(Position);

        public Vector3 PositionOf(int room, Vector3 position)
            => new(position.X, 0.0f - (position.Y + _rooms[room].WorldPos.Y), position.Z);

        public Vector3 LightAt(int room, (Vector3 Position, Vector3 Light)[] face, int plainVertex)
        {
            Vector3 position = PositionOf(room, _rooms[room].Plain.Positions[plainVertex]);
            return face.First(corner => corner.Position == position).Light;
        }

        /// <summary>Gets the light of a face of a sector at the place of a corner of an added face.</summary>
        public Vector3 LightOfFace(int room, AddedRoomCorner corner)
        {
            (Vector3 Position, Vector3 Light)[] ends = PlainFacesOf(room)[corner.Place.Face];
            Vector3 light = Vector3.Zero;

            for (int vertex = 0; vertex < 3; vertex++)
                light += corner.Place.Weights[vertex] * LightAt(room, ends, corner.Place.FirstVertex + vertex);

            return light;
        }

        /// <summary>Gets the light of a corner of an added face.</summary>
        public Vector3 LightOf(int room, int face, AddedRoomCorner corner)
        {
            Vector3 position = PositionOf(room, corner.Position);
            return AddedFacesOf(room)[face].First(there => there.Position == position).Light;
        }

        public WrittenAddedFace[] WrittenAddedOf(int room)
            => [.. RoomGeometryFaces.WrittenAdded(_rooms[room], _settings.Engine.Textures.MaxFaceSpan, TombEngineRoomGeometryRules.Instance)];

        // Faces lie at the same place when a room has no height there. Those are left out.
        public Dictionary<RoomFace, (Vector3 Position, Vector3 Light)[]> PlainFacesOf(int room)
        {
            if (_plainFaces[room] is { } known)
                return known;

            Room plain = _rooms[room];
            ILookup<string, (Vector3 Position, Vector3 Light)[]> faces = FacesOf(room).ToLookup(KeyOf);
            var found = new Dictionary<RoomFace, (Vector3, Vector3)[]>();
            int count = 0;

            foreach ((RoomFace face, TextureArea texture) in RoomGeometryFaces.Written(plain, _settings.Engine.Textures.MaxFaceSpan, null).Select(static written => (written.Face, written.Texture)))
            {
                int sides = _settings.Engine.Textures.HasFaceForEachSide && texture.DoubleSided ? 2 : 1;
                string key = KeyOf([.. Enumerable.Range(0, plain.Plain.CornerCount(face)).Select(number => (PositionOf(room, plain.Plain.Positions[plain.Plain.Corner(face, number)]), Vector3.Zero))]);
                count++;

                if (faces[key].Count() == sides)
                    found.Add(face, [.. faces[key].First().OrderBy(static corner => corner.Position.ToString(), StringComparer.Ordinal)]);
            }

            Assert.IsTrue(found.Count * 10 >= count * 8, $"{found.Count} of {count} faces of {plain.Name}");

            return _plainFaces[room] = found;
        }

        public (Vector3 Position, Vector3 Light)[][] AddedFacesOf(int room)
        {
            if (_addedFaces[room] is { } known)
                return known;

            ILookup<string, (Vector3 Position, Vector3 Light)[]> faces = FacesOf(room).Reverse().ToLookup(KeyOf);

            return _addedFaces[room] = [.. WrittenAddedOf(room).Select(face => faces[KeyOf([.. Enumerable.Range(0, face.CornerCount).Select(number => (PositionOf(room, face.PositionOf(number)), Vector3.Zero))])].First())];
        }

        private static string KeyOf((Vector3 Position, Vector3 Light)[] face)
            => string.Join(' ', face.Select(static corner => corner.Position.ToString()).Order(StringComparer.Ordinal));

        private static Vector3 Position(tr_room_vertex vertex)
            => new(vertex.Position.X, vertex.Position.Y, vertex.Position.Z);

        private IEnumerable<(Vector3 Position, Vector3 Light)[]> FacesOf(int room)
        {
            if (_settings.GameVersion == TRVersion.Game.TombEngine)
            {
                TombEngineRoom written = _compiled.TombEngine(_rooms[room]);

                return written.Polygons.Select(polygon => polygon.Indices.Select(index => (written.Vertices[index].Position + Vector3.Zero, TombEngineShadeColorRules.Instance.ToLight(written.Vertices[index].Color))).ToArray());
            }

            tr_room classic = _compiled.Classic(_rooms[room]);
            var rules = ClassicShadeColorRules.For(_settings);

            return classic.Quads.Select(static quad => quad.Vertices).Concat(classic.Triangles.Select(static triangle => triangle.Vertices))
                .Select(vertices => vertices.Select(index => (Position(classic.Vertices[index]), rules.ToLight(rules.Read(classic.Vertices[index])))).ToArray());
        }
    }
}
