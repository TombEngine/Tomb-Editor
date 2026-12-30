using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Compilers.Lighting;

/// <summary>
/// The light that a view draws at a portal is the one that the compiler writes there. Every corner of every face of a level is compared with its compiled vertex, and after each change
/// of a level the light that is kept is compared with one that is worked out from nothing.
/// </summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public class PortalLightTests
{
    private const int Click = Level.FullClickHeight;

    [TestMethod]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void EveryCornerHasTheColorThatTheCompilerWrites(TRVersion.Game version)
        => AssertLikeCompiled(FourRooms(version), minimumMatched: 100);

    [TestMethod]
    public void RoomLightOf32Bits_HasTheColorThatTheCompilerWrites()
    {
        Level level = FourRooms(TRVersion.Game.TRNG);
        level.Settings.Room32BitLighting = true;

        AssertLikeCompiled(level, minimumMatched: 100);
    }

    [TestMethod]
    [DataRow("Shading", TRVersion.Game.TR4)]
    [DataRow("Shading", TRVersion.Game.TombEngine)]
    [DataRow("FlipRooms", TRVersion.Game.TR4)]
    [DataRow("FlipRooms", TRVersion.Game.TombEngine)]
    [DataRow("FloorPortals", TRVersion.Game.TR4)]
    [DataRow("FloorPortals", TRVersion.Game.TombEngine)]
    [DataRow("Portals", TRVersion.Game.TR4)]
    [DataRow("Portals", TRVersion.Game.TombEngine)]
    public void PortalsOfEveryShape_HaveTheColorsThatTheCompilerWrites(string levelName, TRVersion.Game version)
    {
        Level level = CompileLevels.Build(levelName, version);
        int number = 0;

        // Rooms of one light have nothing to match.
        foreach (Room room in level.ExistingRooms)
        {
            room.Properties.AmbientLight = LightOf(number++);
            room.Properties.LightInterpolationMode = RoomLightInterpolationMode.Interpolate;
        }

        AssertLikeCompiled(level, minimumMatched: 4);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AFastCompile_MatchesNothing(TRVersion.Game version)
    {
        Level level = FourRooms(version);
        level.Settings.FastMode = true;
        Light(level);

        var light = PortalLight.For(level);

        foreach (Room room in level.ExistingRooms)
            Assert.AreSame(room.Drawn.Colors, light.GetColors(room));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheRoomsKeepTheirOwnColors_OrTheCompilerWouldMatchThemTwice(TRVersion.Game version)
    {
        Level level = FourRooms(version);
        Light(level);

        List<Vector3[]> before = [.. level.ExistingRooms.Select(room => room.Drawn.Colors.ToArray())];
        var light = PortalLight.For(level);
        int matched = level.ExistingRooms.Sum(room => MatchedCount(light, room));

        Assert.IsTrue(matched > 100);

        for (int i = 0; i < before.Count; i++)
            CollectionAssert.AreEqual(before[i], level.ExistingRooms[i].Drawn.Colors.ToArray());
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AChangedLight_ChangesTheRoomsThatMeetItsRoom_AndNoOther(TRVersion.Game version)
    {
        Level level = FourRooms(version);
        Light(level);

        Room changed = RoomNamed(level, "South west");
        var light = PortalLight.For(level);

        foreach (Room room in level.ExistingRooms)
            light.GetColors(room);

        changed.Properties.AmbientLight = new Vector3(1.4f, 0.2f, 0.9f);
        changed.RebuildLighting(false);
        light.InvalidateLight(changed);

        Assert.IsTrue(light.Refresh(changed));

        // The room at the opposite corner has no portal to it, but all four rooms meet at the corner in the middle.
        string[] others = [.. level.ExistingRooms.Where(room => room != changed && light.Refresh(room)).Select(room => room.Name).Order(StringComparer.Ordinal)];

        CollectionAssert.AreEqual(new[] { "North east", "North west", "Pool", "South east", "South east (Flipped)" }, others);
        Assert.IsFalse(level.ExistingRooms.Any(light.Refresh), "Nothing changed since.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AfterEachChangeOfTheLevel_TheKeptLightIsTheOneThatANewOneFinds(TRVersion.Game version)
    {
        Level level = FourRooms(version);
        Light(level);

        Room southWest = RoomNamed(level, "South west");
        Room southEast = RoomNamed(level, "South east");
        Room northEast = RoomNamed(level, "North east");
        Room pool = RoomNamed(level, "Pool");
        var light = PortalLight.For(level);

        AssertLikeNew("the start");

        Change("the type of a room", pool, room => room.Properties.Type = RoomType.Normal);
        Change("the interpolation of a room", northEast, room => room.Properties.LightInterpolationMode = RoomLightInterpolationMode.NoInterpolate);
        Change("the interpolation back", northEast, room => room.Properties.LightInterpolationMode = RoomLightInterpolationMode.Default);
        Change("a hidden room", northEast, room => room.Properties.Hidden = true);
        Change("the room shown again", northEast, room => room.Properties.Hidden = false);
        Change("the group of a flip room", southEast, room => room.AlternateGroup = room.AlternateRoom!.AlternateGroup = 5);

        foreach (PortalOpacity opacity in new[] { PortalOpacity.SolidFaces, PortalOpacity.TraversableFaces, PortalOpacity.None })
        {
            Change("the opacity of a portal " + opacity, southWest, room =>
            {
                foreach (PortalInstance portal in room.Portals)
                    portal.Opacity = opacity;
            });
        }

        Change("a raised floor", southWest, room =>
        {
            room.Sectors[4, 4].Floor.XpZp = Click;
            room.Rebuild(relight: true);
        });

        Change("a lowered ceiling beyond a portal", northEast, room =>
        {
            room.Sectors[1, 1].Ceiling.XnZn -= Click;
            room.Rebuild(relight: true);
        });

        void Change(string what, Room room, Action<Room> change)
        {
            change(room);
            light.Invalidate(room);
            AssertLikeNew(what);
        }

        void AssertLikeNew(string what)
        {
            var fresh = PortalLight.For(level);

            foreach (Room room in level.ExistingRooms)
                CollectionAssert.AreEqual(fresh.GetColors(room).ToArray(), light.GetColors(room).ToArray(), $"{room.Name} after {what}");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AddedFacesThatComeAndGo_HaveTheLightThatANewOneFinds(TRVersion.Game version)
    {
        Level level = FourRooms(version);
        Light(level);

        Room room = RoomNamed(level, "South west");
        Room beyond = RoomNamed(level, "South east");
        var light = PortalLight.For(level);
        Vector3[] plain = [.. light.GetColors(room)];

        Assert.AreEqual(0, light.GetAddedColors(room).Count, "The room has none.");

        // A group covers a face at the portal, whose light the other room still gets.
        for (int seed = 0; seed < 4; seed++)
        {
            new RandomAddedFaces(seed).Fill(room.Sectors[4, 2], []);
            new RandomAddedFaces(seed).Fill(room.Sectors[4, 3], []);
        }

        room.Rebuild(relight: true);
        light.Invalidate(room);

        Assert.IsTrue(light.GetAddedColors(room).Zip(room.Added!.Colors).Count(static pair => pair.First != pair.Second) > 20);
        AssertLikeNew();

        // Only the light of the room behind the portal changes.
        Vector3[] before = [.. light.GetAddedColors(room)];

        beyond.Properties.AmbientLight = new Vector3(1.4f, 0.2f, 0.9f);
        beyond.RebuildLighting(false);
        light.InvalidateLight(beyond);

        Assert.IsTrue(light.Refresh(room));
        CollectionAssert.AreNotEqual(before, light.GetAddedColors(room).ToArray());
        AssertLikeNew();

        foreach (Sector sector in room.Sectors)
            sector.Looks.RemoveAddedFaces(static _ => true);

        beyond.Properties.AmbientLight = LightOf(1);
        room.Rebuild(relight: true);
        beyond.RebuildLighting(false);
        light.Invalidate(room);
        light.InvalidateLight(beyond);

        Assert.AreEqual(0, light.GetAddedColors(room).Count);
        CollectionAssert.AreEqual(plain, light.GetColors(room).ToArray());

        void AssertLikeNew()
        {
            var fresh = PortalLight.For(level);

            foreach (Room other in level.ExistingRooms)
            {
                CollectionAssert.AreEqual(fresh.GetColors(other).ToArray(), light.GetColors(other).ToArray(), other.Name);
                CollectionAssert.AreEqual(fresh.GetAddedColors(other).ToArray(), light.GetAddedColors(other).ToArray(), other.Name);
            }
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void RoomsThatWaitForTheirLight_HaveTheLightThatTheyGetLater(TRVersion.Game version)
    {
        Level level = FourRooms(version);
        Room room = RoomNamed(level, "South west");

        for (int seed = 0; seed < 4; seed++)
            new RandomAddedFaces(seed).Fill(room.Sectors[4, 2 + (seed % 2)], []);

        room.Rebuild(relight: false);
        Light(level);

        foreach (Room other in level.ExistingRooms)
        {
            other.Properties.AmbientLight *= new Vector3(0.5f, 0.9f, 1.2f);
            other.InvalidateLighting();
        }

        var waiting = PortalLight.For(level, static other => other.RoomLight.GetWaitingColors(other, false), static other => other.RoomLight.GetWaitingAddedColors(other, other.Added!, false));
        Vector3[] colors = [.. waiting.GetColors(room)];
        Vector3[] added = [.. waiting.GetAddedColors(room)];

        foreach (Room other in level.ExistingRooms)
            other.RebuildLighting(false);

        CollectionAssert.AreEqual(PortalLight.For(level).GetColors(room).ToArray(), colors);
        CollectionAssert.AreEqual(PortalLight.For(level).GetAddedColors(room).ToArray(), added);
        CollectionAssert.AreNotEqual(room.Added!.Colors.ToArray(), added);
    }

    [TestMethod]
    public void GeometryThatWasBuiltAnewUnannounced_IsReadAgain()
    {
        Level level = FourRooms(TRVersion.Game.TR4);
        Light(level);

        Room room = RoomNamed(level, "South west");
        var light = PortalLight.For(level);

        light.GetColors(room);
        room.Sectors[2, 2].Type = SectorType.Wall;
        room.Rebuild(relight: true);
        light.InvalidateLight(room);

        CollectionAssert.AreEqual(PortalLight.For(level).GetColors(room).ToArray(), light.GetColors(room).ToArray());
    }

    // Compiles a level and compares the light of each face corner with the compiled vertex of that corner.
    private static void AssertLikeCompiled(Level level, int minimumMatched)
    {
        CompiledRooms compiled = CompiledRooms.Of(level);
        var light = PortalLight.For(level);
        int matched = 0;

        foreach (Room room in level.ExistingRooms)
        {
            matched += level.IsTombEngine
                ? CountMatched(room, light, TombEngineRoomGeometryRules.Instance, TombEngineShadeColorRules.Instance, vertex => vertex.Color, compiled.TombEngine(room).Vertices)
                : CountMatched(room, light, ClassicRoomGeometryRules.Instance, ClassicShadeColorRules.For(level.Settings), ClassicShadeColorRules.For(level.Settings).Read, compiled.Classic(room).Vertices);
        }

        Assert.IsTrue(matched >= minimumMatched, $"The compiler matched {matched} corners.");
    }

    // The compiler writes the own geometry of a room first, so merging its corners again gives the number of each vertex.
    private static int CountMatched<TVertex, TColor>(Room room, PortalLight light, RoomGeometryRules<TVertex> rules, ShadeColorRules<TColor> colors, Func<TVertex, TColor> read, List<TVertex> compiled)
        where TVertex : notnull where TColor : struct
    {
        var own = new List<TVertex>();
        var merger = new RoomVertexMerger<TVertex>(room, own, rules);
        IReadOnlyList<Vector3> drawn = light.GetColors(room);
        RoomFaces faces = room.Drawn;
        IReadOnlyList<Vector3> unmatched = faces.Colors;
        int matched = 0;

        foreach (WrittenRoomFace written in RoomGeometryFaces.Written(room, room.Level.Settings.Engine.Textures.MaxFaceSpan, reporter: null))
        {
            RoomFace face = written.Face;
            int[] corners = [.. Enumerable.Range(0, faces.CornerCount(face)).Select(number => faces.Corner(face, number))];

            for (int corner = 0; corner < corners.Length; corner++)
            {
                int vertex = merger.GetOrAdd(corners[corner], corner);
                TColor color = read(compiled[vertex]);
                string where = $"{room.Name}, {face.Id}, corner {corner}";

                if (!color.Equals(read(own[vertex])))
                {
                    Assert.AreEqual(colors.ToLight(color), drawn[corners[corner]], where);
                    matched++;
                }
                else if (drawn[corners[corner]] != unmatched[corners[corner]])
                {
                    Assert.AreEqual(colors.ToLight(color), drawn[corners[corner]], where);
                }
            }

            // The two triangles of a quad meet at a diagonal. A seam there would be one that the game does not have.
            for (int i = face.FirstVertex; i < face.FirstVertex + face.VertexCount; i++)
            {
                int same = Array.FindIndex(corners, corner => faces.Positions[corner] == faces.Positions[i]);
                Assert.AreEqual(drawn[corners[same]], drawn[i], $"{room.Name}, the diagonal of the {face.Id}");
            }
        }

        return matched;
    }

    private static int MatchedCount(PortalLight light, Room room)
        => light.GetColors(room).Zip(room.Drawn.Colors).Count(pair => pair.First != pair.Second);

    private static Room RoomNamed(Level level, string name)
        => level.ExistingRooms.Single(room => room.Name == name);

    private static void Light(Level level)
    {
        foreach (Room room in level.ExistingRooms)
            room.RebuildLighting(false);
    }

    private static Vector3 LightOf(int number)
        => new(0.2f + ((number * 5) % 7 * 0.2f), 0.3f + ((number * 3) % 5 * 0.25f), 0.1f + ((number * 4) % 9 * 0.15f));

    // Four rooms round one corner, of which one has a flip room; a pool below one of them that asks to be matched, one that does not, and a room beyond a solid portal; and a room that
    // touches another one without a portal.
    private static Level FourRooms(TRVersion.Game version) => CompileLevels.Build(builder =>
    {
        RoomBuilder southWest = builder.AddRoom("South west", 6, 6);
        RoomBuilder southEast = builder.AddRoom("South east", 6, 6, new VectorInt3(4, 0, 0));
        RoomBuilder northWest = builder.AddRoom("North west", 6, 6, new VectorInt3(0, 0, 4));
        RoomBuilder northEast = builder.AddRoom("North east", 6, 6, new VectorInt3(4, 0, 4));
        RoomBuilder pool = builder.AddRoom("Pool", 4, 4, new VectorInt3(1, -4 * Click, 1), ceiling: 4 * Click);
        RoomBuilder stillPool = builder.AddRoom("Still pool", 4, 4, new VectorInt3(5, -4 * Click, 5), ceiling: 4 * Click);
        RoomBuilder window = builder.AddRoom("Window", 6, 6, new VectorInt3(8, 0, 4));
        builder.AddRoom("Alone", 6, 6, new VectorInt3(8, 0, 0));

        int number = 0;

        foreach (Room room in builder.Level.ExistingRooms)
            room.Properties.AmbientLight = LightOf(number++);

        pool.Room.Properties.Type = RoomType.Water;
        pool.Room.Properties.LightInterpolationMode = RoomLightInterpolationMode.Interpolate;
        stillPool.Room.Properties.Type = RoomType.Water;

        southWest.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, southEast.Room);
        southWest.Portal(new RectangleInt2(1, 5, 4, 5), PortalDirection.WallPositiveZ, northWest.Room);
        northWest.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, northEast.Room);
        southEast.Portal(new RectangleInt2(1, 5, 4, 5), PortalDirection.WallPositiveZ, northEast.Room);
        southWest.Portal(new RectangleInt2(2, 2, 3, 3), PortalDirection.Floor, pool.Room);
        northEast.Portal(new RectangleInt2(2, 2, 3, 3), PortalDirection.Floor, stillPool.Room);
        northEast.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, window.Room, PortalOpacity.SolidFaces);

        southWest.Add(new LightInstance(LightType.Point) { Position = new Vector3(4.5f * 1024.0f, 2.0f * Click, 4.5f * 1024.0f), Color = new Vector3(1.0f, 0.8f, 0.6f), InnerRange = 1.0f, OuterRange = 4.0f });
        northEast.Add(new LightInstance(LightType.Point) { Position = new Vector3(2.0f * 1024.0f, Click, 3.0f * 1024.0f), Color = new Vector3(0.3f, 0.9f, 1.0f), InnerRange = 1.0f, OuterRange = 5.0f });

        RoomBuilder flipped = builder.AddFlipRoom(southEast.Room, 1);
        flipped.Room.Properties.AmbientLight = new Vector3(1.1f, 0.1f, 0.4f);
        flipped.Floor(new RectangleInt2(1, 1, 2, 2), Click);
    }, version);
}
