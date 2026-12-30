using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>What the compilers write for the faces that extensions add to a room.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class AddedFacesCompileTests
{
    private const int Size = AddedFaceCorner.PlaceSize;

    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Compilers", "Goldens");

    private static readonly ImmutableArray<AddedFaceCorner> s_square = [new(0, Size), new(Size, Size), new(Size, 0), new(0, 0)];

    // The strongest check at once of the vertices, the light at the portals, the effects, the textures and the normals: copies that cover the faces of a level are the level.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void CopiesThatCoverTheFacesOfALevel_AreWrittenAsTheFaces(TRVersion.Game version)
    {
        foreach (string name in CompileLevels.Names)
        {
            Level plain = CompileLevels.Build(name, version);
            Level covered = CompileLevels.Build(name, version);
            int copies = 0;

            foreach (Room room in covered.ExistingRooms)
            {
                copies += AddedFaceCopies.AddTo(room, coversFaces: true);
                room.BuildGeometry();
            }

            Assert.IsTrue(copies > 10, name);

            var expected = CompiledRooms.Of(plain);
            var actual = CompiledRooms.Of(covered);

            foreach ((Room plainRoom, Room coveredRoom) in plain.ExistingRooms.Zip(covered.ExistingRooms))
            {
                string at = $"{version}, {name}, {plainRoom.Name}";

                // Two rooms are higher than the numbers of the classic files reach. Added faces are left out there, and the faces of the sectors that they cover are written.
                AssertSame(TexturesOf(plainRoom), TexturesOf(coveredRoom), at);

                if (version == TRVersion.Game.TombEngine)
                {
                    // Where the faces at a vertex cancel each other out or meet at a portal under a sharp angle, the first one decides about the normal, and the copies have another order.
                    bool hasNormals = name is not ("Portals" or "Edges");
                    AssertSame(FacesOf(expected.TombEngine(plainRoom), hasNormals), FacesOf(actual.TombEngine(coveredRoom), hasNormals), at);
                    Assert.AreEqual(expected.TombEngine(plainRoom).Vertices.Count, actual.TombEngine(coveredRoom).Vertices.Count, at);
                }
                else
                {
                    AssertSame(FacesOf(expected.Classic(plainRoom)), FacesOf(actual.Classic(coveredRoom)), at);
                    Assert.AreEqual(expected.Classic(plainRoom).Vertices.Count, actual.Classic(coveredRoom).Vertices.Count, at);
                }
            }
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AFewFacesOfEachKind(TRVersion.Game version)
    {
        Level level = LevelWithAFewFaces(version, out Room room);
        var text = new StringBuilder();

        var rooms = CompiledRooms.Of(level);

        foreach (string line in version == TRVersion.Game.TombEngine ? DescribeRoom(rooms.TombEngine(room)) : DescribeRoom(rooms.Classic(room)))
            text.AppendLine(line);

        Golden.Verify(s_goldenFolder, "AddedFaces." + version, text.ToString());
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheStatisticsAreTheNumbersOfTheCompiledRoom(TRVersion.Game version)
    {
        Level level = CompileLevels.Build("Slopes", version);
        var random = new RandomAddedFaces(3);

        foreach (Room room in level.ExistingRooms)
        {
            foreach (Sector sector in room.Sectors)
                random.Fill(sector, [level.Settings.Textures[0]]);

            room.Rebuild(relight: true, highQualityLighting: true);
        }

        var compiled = CompiledRooms.Of(level);

        foreach (Room room in level.ExistingRooms)
        {
            Assert.IsTrue(room.Added!.Faces.Count > 100);
            room.GetGeometryStatistics(out int vertices, out int faces);

            if (version == TRVersion.Game.TombEngine)
            {
                // The vertices are counted by the rules of the classic engines, whose colors have fewer steps.
                Assert.AreEqual(compiled.TombEngine(room).Polygons.Count, faces);
                continue;
            }

            tr_room written = compiled.Classic(room);

            Assert.AreEqual(written.Quads.Count + written.Triangles.Count, faces);
            Assert.AreEqual(written.Vertices.Count, vertices);
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AHiddenRoomHasNone(TRVersion.Game version)
    {
        Level level = LevelWithAFewFaces(version, out Room room);
        room.Properties.Hidden = true;

        room.GetGeometryStatistics(out _, out int counted);
        Assert.AreEqual(0, counted);
        Assert.AreEqual(0, FaceCountOf(CompiledRooms.Of(level), room));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AGroupThatReachesTooFarForTheFile_IsLeftOutWithOneWarning_AndWhatItCoversIsWritten(TRVersion.Game version)
    {
        Level level = CompileLevels.Build(static builder => builder.AddRoom("Far", 4, 4), version);
        Room room = level.ExistingRooms.First();
        int plain = FaceCountOf(CompiledRooms.Of(CompileLevels.Build(static builder => builder.AddRoom("Far", 4, 4), version)), null);

        var far = new AddedFaceCorner(Size, Size) { OffsetX = short.MaxValue };
        ImmutableArray<AddedFaceCorner> corners = [.. s_square, far, far with { OffsetX = 0, OffsetY = 500 }];

        // Where another group covers the same face, the face is not written again.
        room.Sectors[1, 1].Looks.AddFaces(new AddedFaceGroup("test.far", new AddedFaceTarget(SectorFace.Floor), corners, [new(0, 4, 2), new(3, 4, 2), new(0, 5, 2)]) { CoversFace = true, ExtensionName = "Far" });
        room.Sectors[2, 2].Looks.AddFaces(new AddedFaceGroup("test.far", new AddedFaceTarget(SectorFace.Floor), corners, [new(0, 4, 2)]) { CoversFace = true, ExtensionName = "Far" });
        room.Sectors[2, 2].Looks.AddFaces(new AddedFaceGroup("test.near", new AddedFaceTarget(SectorFace.Floor), s_square, [new(0, 1, 2), new(0, 2, 3)]) { CoversFace = true });
        room.BuildGeometry();

        bool isTombEngine = version == TRVersion.Game.TombEngine;
        room.GetGeometryStatistics(out _, out int counted);
        CompiledRooms? rooms = null;
        CompiledLevel compiled = CompiledRooms.Compile(level, made => rooms = made);

        Assert.AreEqual(plain + (isTombEngine ? 4 : 1), FaceCountOf(rooms!, room));

        // The editor counts by the rules of the classic engines.
        Assert.AreEqual(plain + 1, counted);

        string[] warnings = [.. compiled.Warnings.Where(static warning => warning.Contains("reach too far", StringComparison.Ordinal))];

        CollectionAssert.AreEqual(isTombEngine
            ? []
            : new[] { "The faces that 'Far' added to sector (1,1) in room Far reach too far for the level file. They were left out.", "The faces that 'Far' added to sector (2,2) in room Far reach too far for the level file. They were left out." },
            warnings);
    }

    // Such faces fall away when they are placed, and a file can hold a group that has none.
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AGroupWithNothingToDraw_LeavesTheFaceOfTheSector(TRVersion.Game version)
    {
        Level level = CompileLevels.Build(static builder => builder.AddRoom("Room", 4, 4), version);
        Room room = level.ExistingRooms.First();
        int plain = FaceCountOf(CompiledRooms.Of(level), room);

        room.Sectors[1, 1].Looks.AddFaces(new AddedFaceGroup("test.none", new AddedFaceTarget(SectorFace.Floor), [], []) { CoversFace = true });
        room.Sectors[2, 2].Looks.AddFaces(new AddedFaceGroup("test.line", new AddedFaceTarget(SectorFace.Floor), [new(0, 0), new(512, 512), new(Size, Size)], [new(0, 1, 2)]) { CoversFace = true });
        room.BuildGeometry();

        Assert.IsFalse(room.Added!.Covers(new FaceId(1, 1, SectorFace.Floor)) || room.Added.Covers(new FaceId(2, 2, SectorFace.Floor)));
        Assert.AreEqual(0, room.Added.Faces.Count);
        Assert.AreEqual(plain, FaceCountOf(CompiledRooms.Of(level), room));
    }

    // The faces have the two faults in turn.
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AGroupWithTwoFaults_HasOneWarningOfEach(TRVersion.Game version)
    {
        Level level = CompileLevels.Build(static builder => builder.AddRoom("Faults", 4, 4), version);
        Room room = level.ExistingRooms.First();

        TextureArea outside = new() { Texture = level.Settings.Textures[0], TexCoord0 = new Vector2(-900.0f, -900.0f), TexCoord1 = new Vector2(-800.0f, -900.0f), TexCoord2 = new Vector2(-800.0f, -800.0f) };
        TextureArea missing = outside with { Texture = new LevelTexture(level.Settings, "missing.png") };

        room.Sectors[1, 1].Looks.AddFaces(new AddedFaceGroup("test.faults", new AddedFaceTarget(SectorFace.Floor), s_square,
            [new(0, 1, 2), new(0, 2, 3), new(0, 1, 2), new(0, 2, 3), new(0, 1, 2)], [outside, missing, outside, missing, outside]));
        room.BuildGeometry();

        CompiledLevel compiled = CompiledRooms.Compile(level, static _ => { });

        Assert.AreEqual(1, compiled.Warnings.Count(static warning => warning.Contains("out of bounds at sector (1,1) in room Faults", StringComparison.Ordinal)));
        Assert.AreEqual(1, compiled.Warnings.Count(static warning => warning.Contains("Missing texture at sector (1,1) in room Faults", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, 1500)]
    [DataRow(TRVersion.Game.TR4, 8192)]
    public void MoreFacesThanTheEngineTakes_AreTheNormalWarnings_AndAllAreWritten(TRVersion.Game version, int places)
    {
        Level level = LevelWithGrids(version, sectors: 4, parts: 60);
        Room room = level.ExistingRooms.First();
        CompiledRooms? rooms = null;
        CompiledLevel compiled = CompiledRooms.Compile(level, made => rooms = made);
        tr_room written = rooms!.Classic(room);

        room.GetGeometryStatistics(out int vertices, out int faces);

        Assert.AreEqual(vertices, written.Vertices.Count);
        Assert.AreEqual(faces, FaceCountOf(rooms, room));
        Assert.IsTrue(faces > 4 * 3600);

        string aboutVertices = compiled.Warnings.Single(static warning => warning.Contains(" vertices, but ", StringComparison.Ordinal));
        string aboutFaces = compiled.Warnings.Single(static warning => warning.Contains(" polygons, while limit ", StringComparison.Ordinal));

        StringAssert.Contains(aboutVertices, $"has {vertices} vertices");
        StringAssert.Contains(aboutVertices, $"room for {places}");
        StringAssert.Contains(aboutVertices, "Extensions added 14400 faces to it");
        StringAssert.Contains(aboutFaces, "Extensions added 14400 faces to it");
        AssertWhole(compiled, written, version);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TR1X)]
    public void MoreVerticesThanTheFileCanCount_LeaveAddedFacesOut_AndTheFileIsWhole(TRVersion.Game version)
    {
        Level level = LevelWithGrids(version, sectors: 17, parts: 63);
        Room room = level.ExistingRooms.First();

        for (int i = 0; i < 3; i++)
            room.AddObject(level, new SpriteInstance { Sequence = (int)WadFixture.SpriteSequenceId, Position = new Vector3(1536.0f, 256.0f, 1536.0f) });

        CompiledRooms? rooms = null;
        CompiledLevel compiled = CompiledRooms.Compile(level, made => rooms = made);
        tr_room written = rooms!.Classic(room);

        // Where a face with a texture on both sides is two, there are too many quads before there are too many vertices.
        Assert.IsTrue(int.Max(written.Vertices.Count, written.Quads.Count) is > 57000 and <= ushort.MaxValue, $"{written.Vertices.Count} vertices, {written.Quads.Count} quads");
        StringAssert.Contains(compiled.Warnings.Single(static warning => warning.Contains("than the level file can hold", StringComparison.Ordinal)), "faces that extensions added to it were left out");
        AssertWhole(compiled, written, version);
        AssertNoHoles(written);
    }

    [TestMethod]
    public void MoreQuadsThanTheFileCanCount_LeaveAddedFacesOut_AndTheFileIsWhole()
    {
        Level level = LevelWithGrids(TRVersion.Game.TR4, sectors: 9, parts: 63, layers: 2);
        CompiledRooms? rooms = null;
        CompiledLevel compiled = CompiledRooms.Compile(level, made => rooms = made);
        tr_room written = rooms!.Classic(level.ExistingRooms.First());

        Assert.IsTrue(written.Quads.Count is > 57000 and <= ushort.MaxValue, written.Quads.Count.ToString());
        Assert.IsTrue(compiled.Warnings.Any(static warning => warning.Contains("than the level file can hold", StringComparison.Ordinal)));
        AssertWhole(compiled, written, TRVersion.Game.TR4);
        AssertNoHoles(written);
    }

    [TestMethod]
    public void ManyMoreFacesThanAClassicFileCanCount_GoIntoTombEngine()
    {
        Level level = LevelWithGrids(TRVersion.Game.TombEngine, sectors: 17, parts: 63);
        TombEngineRoom written = CompiledRooms.Of(level).TombEngine(level.ExistingRooms.First());

        Assert.IsTrue(written.Vertices.Count > ushort.MaxValue);
        Assert.IsTrue(written.Polygons.Count > 17 * 63 * 63);
    }

    [TestMethod]
    public void AFlatGroupHasTheNormalOfEachFace_AndDoesNotChangeTheFacesBesideIt()
    {
        AddedFaceCorner top = new(Size / 2, Size / 2) { OffsetY = 512 };
        ImmutableArray<AddedFacePolygon> pyramid = [new(0, 1, 4), new(1, 2, 4), new(2, 3, 4), new(3, 0, 4)];

        (TombEngineRoom flat, Room flatRoom) = Compile(isSmooth: false);
        (TombEngineRoom smooth, _) = Compile(isSmooth: true);
        var plainRooms = CompiledRooms.Of(CompileLevels.Build(static builder => builder.AddRoom("Room", 5, 5), TRVersion.Game.TombEngine));
        TombEngineRoom plain = plainRooms.TombEngine(plainRooms.Rooms.Single());

        TombEnginePolygon[] flatSides = [.. SidesOf(flat)];
        TombEnginePolygon[] smoothSides = [.. SidesOf(smooth)];

        Assert.AreEqual(4, flatSides.Length);
        Assert.IsTrue(flatSides.All(static side => side.Normals.All(normal => normal == -side.Normal)));
        Assert.IsTrue(flatSides.All(static side => side.Tangents.All(IsUnit) && side.Binormals.All(IsUnit)));

        // The corners of the smooth ones that lie at the top share one normal, which points up.
        Vector3[] atTop = [.. smoothSides.Select(side => side.Normals[side.Indices.FindIndex(index => smooth.Vertices[index].Position.Y == -512.0f)])];
        Assert.AreEqual(1, atTop.Distinct().Count());
        Assert.AreEqual(1.0f, MathF.Abs(atTop[0].Y), 0.001f);

        // The faces of the sectors are the same as without the flat group; the smooth one goes over into those beside it.
        CollectionAssert.AreEqual(FacesOf(plain), FacesOf(flat).Where(line => !flatSides.Any(side => Describe(flat, side) == line)).ToArray());
        CollectionAssert.AreNotEqual(FacesOf(plain), FacesOf(smooth).Where(line => !smoothSides.Any(side => Describe(smooth, side) == line)).ToArray());

        Assert.AreEqual(4, flatRoom.Added!.Faces.Count);

        (TombEngineRoom, Room) Compile(bool isSmooth)
        {
            Level level = CompileLevels.Build(static builder => builder.AddRoom("Room", 5, 5), TRVersion.Game.TombEngine);
            Room room = level.ExistingRooms.First();
            room.Sectors[2, 2].Looks.AddFaces(new AddedFaceGroup("test.pyramid", new AddedFaceTarget(SectorFace.Floor), [.. s_square, top], pyramid) { IsSmooth = isSmooth });
            room.BuildGeometry();

            return (CompiledRooms.Of(level).TombEngine(room), room);
        }

        static IEnumerable<TombEnginePolygon> SidesOf(TombEngineRoom room)
            => room.Polygons.Where(polygon => polygon.Indices.Any(index => room.Vertices[index].Position.Y == -512.0f && room.Vertices[index].Position is { X: 2560.0f, Z: 2560.0f }));
    }

    // The common corners of the sectors lie on the floor and are darker, all others are higher. The light of a common corner depends on other ends in each sector.
    [TestMethod]
    [DataRow(1.0f)]
    [DataRow(0.5f)]
    public void ACommonCornerOfSmoothSectors_IsOneVertexWithOneNormal(float color)
    {
        const int Parts = 4;

        Level level = CompileLevels.Build(static builder => builder.AddRoom("Room", 5, 5), TRVersion.Game.TombEngine);
        Room room = level.ExistingRooms.First();

        for (int x = 1; x < 4; x++)
        {
            for (int z = 1; z < 4; z++)
                room.Sectors[x, z].Looks.AddFaces(Bumps(x, z));
        }

        room.BuildGeometry();

        TombEngineRoom written = CompiledRooms.Of(level).TombEngine(room);

        var places = written.Polygons.Where(polygon => polygon.Indices.Any(index => written.Vertices[index].Position.Y is < 0.0f and > -100.0f))
            .SelectMany(static polygon => polygon.Indices.Zip(polygon.Normals, static (index, normal) => (Index: index, Normal: normal)))
            .Where(corner => written.Vertices[corner.Index].Position is { Y: 0.0f } position && position.X % Size == 0.0f && position.Z % Size == 0.0f)
            .GroupBy(corner => written.Vertices[corner.Index].Position)
            .ToArray();

        Assert.AreEqual(16, places.Length);

        foreach (var place in places)
        {
            Assert.AreEqual(1, place.Select(static corner => corner.Index).Distinct().Count(), $"{place.Key}");

            // The back of a face looks the other way.
            Assert.AreEqual(1, place.Select(static corner => corner.Normal.Y < 0.0f ? corner.Normal : -corner.Normal).Distinct().Count(), $"{place.Key}: {string.Join(' ', place)}");
        }

        AddedFaceGroup Bumps(int x, int z)
        {
            ImmutableArray<AddedFaceCorner> corners = [.. from up in Enumerable.Range(0, Parts + 1) from along in Enumerable.Range(0, Parts + 1)
                let isCommon = along % Parts == 0 && up % Parts == 0
                select new AddedFaceCorner((ushort)(along * Size / Parts), (ushort)(up * Size / Parts))
                {
                    Color = new Vector3(isCommon ? color : 1.0f),
                    OffsetY = (short)(isCommon ? 0 : (((((x * Parts) + along) * 37) + (((z * Parts) + up) * 53)) % 90) + 1)
                }];

            ImmutableArray<AddedFacePolygon> faces = [.. from up in Enumerable.Range(0, Parts) from along in Enumerable.Range(0, Parts) let lower = (up * (Parts + 1)) + along
                select new AddedFacePolygon((ushort)(lower + Parts + 1), (ushort)(lower + Parts + 2), (ushort)(lower + 1), (ushort)lower)];

            return new AddedFaceGroup("test.bumps", new AddedFaceTarget(SectorFace.Floor), corners, faces) { CoversFace = true };
        }
    }

    // The side of a bump runs from the face to a corner above the same place, where the texture of the sector has only a line to show.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ASideThatStandsOnALine_HasDirectionsForItsTexture(bool isSmooth)
    {
        Level level = CompileLevels.Build(static builder => builder.AddRoom("Room", 4, 4), TRVersion.Game.TombEngine);
        Room room = level.ExistingRooms.First();

        room.Sectors[1, 1].Looks.AddFaces(new AddedFaceGroup("test.side", new AddedFaceTarget(SectorFace.Floor),
            [new(0, 512), new(Size, 512), new(Size, 512) { OffsetY = 256 }, new(0, 512) { OffsetY = 256 }], [new(0, 1, 2, 3)]) { IsSmooth = isSmooth });
        room.BuildGeometry();

        TombEngineRoom written = CompiledRooms.Of(level).TombEngine(room);

        Assert.IsTrue(room.Added!.Faces.Count > 0);
        Assert.IsTrue(written.Polygons.All(static polygon => polygon.Normals.All(IsUnit) && polygon.Tangents.All(IsUnit) && polygon.Binormals.All(IsUnit)));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ThePartsOfAFaceWithAnAnimatedTexture_PlayTheAnimation(TRVersion.Game version)
    {
        Level level = LevelWithGrids(version, sectors: 1, parts: 2, isAnimated: true);
        AnimatedTextureSet set = level.Settings.AnimatedTextureSets.Single();
        Room room = level.ExistingRooms.First();
        AnimatedTextureFrame frame = set.Frames[0];

        room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, new TextureArea
        {
            Texture = frame.Texture,
            TexCoord0 = frame.TexCoord0,
            TexCoord1 = frame.TexCoord1,
            TexCoord2 = frame.TexCoord2,
            TexCoord3 = frame.TexCoord3
        });

        room.BuildGeometry();

        CompiledRooms rooms = CompiledRooms.Of(level);
        int[] sequences = [.. version == TRVersion.Game.TombEngine ? SequencesOf(rooms.TombEngine(room)) : SequencesOf(rooms, rooms.Classic(room))];

        // Each quarter of the frame has the same quarter of the other frames.
        Assert.AreEqual(4, sequences.Distinct().Count(), string.Join(" ", sequences));
        Assert.AreEqual(4, sequences.Length);
    }

    // The animations of the parts of the floor: they have a corner in the middle of the sector.
    private static IEnumerable<int> SequencesOf(TombEngineRoom room)
        => room.Polygons.Where(polygon => polygon.Indices.Any(index => room.Vertices[index].Position is { X: 1536.0f, Z: 1536.0f })).Select(static polygon => polygon.AnimatedSequence);

    private static IEnumerable<int> SequencesOf(CompiledRooms rooms, tr_room room)
    {
        var textures = (TexInfoManager)CompilerStateText.RequiredField(rooms.Compiler, "_textureInfoManager");

        return room.Quads.Where(quad => quad.Vertices.Any(index => room.Vertices[index].Position is { X: 1536, Z: 1536 }))
            .Select(quad => textures.AnimatedTextures.ToList().FindIndex(animation => animation.Value.Contains((ushort)(quad.Texture & 0x7FFF))));
    }

    private static void AssertSame(string[] expected, string[] actual, string at)
    {
        if (!expected.SequenceEqual(actual))
            Assert.Fail(at + Environment.NewLine + LineDiff.Describe(string.Join("\n", expected), string.Join("\n", actual)));
    }

    private static bool IsUnit(Vector3 vector)
        => MathF.Abs(vector.Length() - 1.0f) < 0.001f;

    private static int FaceCountOf(CompiledRooms rooms, Room? room)
    {
        room ??= rooms.Rooms.Single();

        return room.Level.IsTombEngine ? rooms.TombEngine(room).Polygons.Count : rooms.Classic(room).Quads.Count + rooms.Classic(room).Triangles.Count;
    }

    // The floor of each sector is there once or more, from the grid or from the sector itself.
    private static void AssertNoHoles(tr_room room)
    {
        var areas = new Dictionary<(int X, int Z), int>();

        foreach (tr_face4 quad in room.Quads)
        {
            tr_vertex[] corners = [.. quad.Vertices.Select(index => room.Vertices[index].Position)];

            if (corners.Any(static corner => corner.Y != 0))
                continue;

            int left = corners.Min(static corner => corner.X), front = corners.Min(static corner => corner.Z);
            areas[(left / Size, front / Size)] = areas.GetValueOrDefault((left / Size, front / Size)) + ((corners.Max(static corner => corner.X) - left) * (corners.Max(static corner => corner.Z) - front));
        }

        for (int x = 1; x < 19; x++)
        {
            for (int z = 1; z < 3; z++)
                Assert.IsTrue(areas.GetValueOrDefault((x, z)) >= Size * Size, $"({x}, {z}): {areas.GetValueOrDefault((x, z))}");
        }
    }

    // What the reader of WadTool finds behind the rooms is there only when the sizes of the rooms are right.
    private static void AssertWhole(CompiledLevel compiled, tr_room room, TRVersion.Game version)
    {
        Assert.IsTrue(room.Vertices.Count <= ushort.MaxValue && room.Quads.Count <= ushort.MaxValue && room.Triangles.Count <= ushort.MaxValue);
        Assert.IsTrue(room.Quads.All(quad => quad.Vertices.All(index => index < room.Vertices.Count)));
        Assert.IsTrue(room.Triangles.All(triangle => triangle.Vertices.All(index => index < room.Vertices.Count)));

        // The faces are where they belong: no index went around the end of its 16 bits.
        Assert.IsTrue(room.Quads.All(quad => quad.Vertices.Max(index => room.Vertices[index].Position.X) - quad.Vertices.Min(index => room.Vertices[index].Position.X) <= 1024));

        if (version is TRVersion.Game.TR1X)
            return;

        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + version switch { TRVersion.Game.TR1 => ".phd", TRVersion.Game.TR4 => ".tr4", TRVersion.Game.TR5 => ".trc", _ => ".tr2" });

        try
        {
            File.WriteAllBytes(file, compiled.File);
            var level = new TombLib.Wad.TrLevels.TrLevel();
            level.LoadLevel(file, false);

            Assert.AreEqual(1, level.Moveables.Count(static moveable => moveable.ObjectID == CompileLevels.SecondMoveableId));
        }
        finally
        {
            File.Delete(file);
        }
    }

    // A room whose floors have a grid of many small quads, or several at the same places, which share their vertices.
    private static Level LevelWithGrids(TRVersion.Game version, int sectors, int parts, int layers = 1, bool isAnimated = false)
    {
        Level level = CompileLevels.Build(static builder => builder.AddRoom("Grids", 20, 4), version);

        // Thousands of parts of a frame would be as many animations, which take long to pack.
        if (!isAnimated)
            level.Settings.AnimatedTextureSets.Clear();

        Room room = level.ExistingRooms.First();

        for (int sector = 0; sector < sectors; sector++)
        {
            for (int layer = 0; layer < layers; layer++)
            {
                ImmutableArray<AddedFaceCorner> corners = [.. from up in Enumerable.Range(0, parts + 1) from along in Enumerable.Range(0, parts + 1)
                    select new AddedFaceCorner((ushort)(along * Size / parts), (ushort)(up * Size / parts))];

                ImmutableArray<AddedFacePolygon> faces = [.. from up in Enumerable.Range(0, parts) from along in Enumerable.Range(0, parts)
                    let lower = up * (parts + 1) + along let upper = lower + parts + 1
                    select new AddedFacePolygon((ushort)upper, (ushort)(upper + 1), (ushort)(lower + 1), (ushort)lower)];

                room.Sectors[1 + sector % 18, 1 + sector / 18].Looks.AddFaces(
                    new AddedFaceGroup("test.grid" + layer, new AddedFaceTarget(SectorFace.Floor), corners, faces) { CoversFace = layer == 0 });
            }
        }

        room.BuildGeometry();
        return level;
    }

    private static Level LevelWithAFewFaces(TRVersion.Game version, out Room room)
    {
        Level level = CompileLevels.Build(static builder =>
        {
            RoomBuilder small = builder.AddRoom("Small", 4, 4);
            small.Room.Properties.AmbientLight = new Vector3(0.4f, 0.5f, 0.6f);
            small.Add(new LightInstance(LightType.Sun) { Position = new Vector3(1536.0f, 768.0f, 1536.0f), RotationX = -60.0f, RotationY = 30.0f, Intensity = 0.5f });
        }, version);

        room = level.ExistingRooms.First();

        Texture texture = level.Settings.Textures[0];
        AddedFaceCorner top = new(400, 600) { OffsetX = 20, OffsetY = 200, OffsetZ = -10 };
        ImmutableArray<AddedFaceCorner> hill = [.. s_square, top];
        ImmutableArray<AddedFacePolygon> sides = [new(0, 1, 4), new(1, 2, 4), new(2, 3, 4), new(3, 0, 4)];

        TextureArea own = new()
        {
            Texture = texture,
            TexCoord0 = new Vector2(8.0f, 0.0f),
            TexCoord1 = new Vector2(24.0f, 0.0f),
            TexCoord2 = new Vector2(24.0f, 16.0f),
            TexCoord3 = new Vector2(8.0f, 16.0f),
            DoubleSided = true
        };

        room.Sectors[1, 1].Looks.AddFaces(new AddedFaceGroup("test.hill", new AddedFaceTarget(SectorFace.Floor), hill, sides) { CoversFace = true });
        room.Sectors[2, 1].Looks.AddFaces(new AddedFaceGroup("test.hill", new AddedFaceTarget(SectorFace.Floor), hill, sides) { CoversFace = true, IsSmooth = false });

        room.Sectors[1, 2].Looks.AddFaces(new AddedFaceGroup("test.sheet", new AddedFaceTarget(SectorFace.Ceiling),
            [new(256, 256) { OffsetY = -100, Color = new Vector3(1.0f, 0.5f, 0.25f) }, new(768, 256) { OffsetY = -100 }, new(768, 768) { OffsetY = -100 }, new(256, 768) { OffsetY = -100 }],
            [new(0, 1, 2, 3)], [own]) { IsLitByRoom = false });

        SectorFaceIdentity wall = room.Plain.SectorFaces().First(static face => face.Face.IsWall());

        room.Sectors[wall.Position.X, wall.Position.Y].Looks.AddFaces(new AddedFaceGroup("test.relief", new AddedFaceTarget(wall.Face),
            [new(0, Size), new(Size, Size), new(Size, 0) { OffsetX = 60, OffsetZ = 60 }, new(0, 0) { OffsetX = 60, OffsetZ = 60 }], [new(0, 1, 2, 3)]) { CoversFace = true });

        room.BuildGeometry();
        return level;
    }

    private static string[] TexturesOf(Room room)
    {
        float span = room.Level.Settings.Engine.Textures.MaxFaceSpan;

        IEnumerable<string> plain = RoomGeometryFaces.Written(room, span, null)
            .Select(face => Line(room.Drawn.CornerCount(face.Face), number => room.Drawn.Positions[room.Drawn.Corner(face.Face, number)], face.FrontTexture, face.BackTexture));

        IEnumerable<string> added = RoomGeometryFaces.WrittenAdded(room, span, TombEngineRoomGeometryRules.Instance)
            .Select(static face => Line(face.CornerCount, face.PositionOf, face.FrontTexture, face.BackTexture));

        return [.. plain.Concat(added).Order(StringComparer.Ordinal)];

        static string Line(int count, Func<int, Vector3> positionOf, TextureArea front, TextureArea back)
            => string.Join(" ", Enumerable.Range(0, count).Select(number => $"{positionOf(number)} {front.GetTexCoord(number)} {back.GetTexCoord(number)}")) + $" {front.BlendMode} {front.DoubleSided}";
    }

    private static string[] FacesOf(tr_room room)
    {
        // The normal in a vertex of TR5 is that of the last face that uses it, so it depends on the order of the faces.
        IEnumerable<string> quads = room.Quads.Select(quad => string.Join(" ", quad.Vertices.Select(VertexOf)) + (quad.Texture & 0x8000));
        IEnumerable<string> triangles = room.Triangles.Select(triangle => string.Join(" ", triangle.Vertices.Select(VertexOf)) + (triangle.Texture & 0x8000));

        return [.. quads.Concat(triangles).Order(StringComparer.Ordinal)];

        string VertexOf(ushort index)
            => VertexText(room.Vertices[index]);
    }

    private static string VertexText(tr_room_vertex vertex)
        => $"({vertex.Position.X} {vertex.Position.Y} {vertex.Position.Z}) {vertex.Lighting1:X} {vertex.Lighting2:X} {vertex.Color:X} {vertex.Attributes:X}";

    private static string[] FacesOf(TombEngineRoom room, bool hasNormals = true)
        => [.. room.Polygons.Select(polygon => Describe(room, polygon, hasNormals)).Order(StringComparer.Ordinal)];

    private static string Describe(TombEngineRoom room, TombEnginePolygon polygon, bool hasNormals = true)
    {
        IEnumerable<string> corners = polygon.Indices.Select((index, corner) => room.Vertices[index] is var vertex
            ? $"{vertex.Position} {vertex.Color} {vertex.Glow} {vertex.Move} {vertex.Locked} n {(hasNormals ? Rounded(polygon.Normals[corner]) : "?")} t {Rounded(polygon.Tangents[corner])} b {Rounded(polygon.Binormals[corner])}" : string.Empty);

        return string.Join(" ", corners) + $" {polygon.BlendMode} {polygon.Animated} {polygon.MaterialIndex}";
    }

    // A sum in another order has another last digit.
    private static string Rounded(Vector3 vector)
        => string.Join(",", new[] { vector.X, vector.Y, vector.Z }.Select(static value => Invariant.F(MathF.Round(value, 3) + 0.0f)));

    private static IEnumerable<string> DescribeRoom(tr_room room)
    {
        yield return "== vertices ==";

        foreach (tr_room_vertex vertex in room.Vertices)
            yield return VertexText(vertex) + " " + Rounded(vertex.Normal);

        yield return "== quads ==";

        foreach (tr_face4 quad in room.Quads)
            yield return string.Join(",", quad.Vertices) + " " + quad.Texture.ToString("X");

        yield return "== triangles ==";

        foreach (tr_face3 triangle in room.Triangles)
            yield return string.Join(",", triangle.Vertices) + " " + triangle.Texture.ToString("X");
    }

    private static IEnumerable<string> DescribeRoom(TombEngineRoom room)
    {
        yield return "== vertices ==";

        foreach (TombEngineVertex vertex in room.Vertices)
            yield return Rounded(vertex.Position) + " " + Rounded(vertex.Color);

        yield return "== polygons ==";

        foreach (TombEnginePolygon polygon in room.Polygons)
            yield return string.Join(",", polygon.Indices) + " " + polygon.TextureId + " n " + string.Join(" ", polygon.Normals.Select(Rounded));
    }
}
