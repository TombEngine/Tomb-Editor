using System.Numerics;
using System.Runtime.InteropServices;
using TestSupport;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>The faces that extensions added to sectors, in the pictures of the 3D view and in what the renderer hands to the graphics card.</summary>
[TestClass]
public sealed class AddedFacesRenderingTests
{
    private const int ImageSize = 256;
    private const int Parts = 4;

    private static readonly AddedFaceTarget s_floor = new(SectorFace.Floor);

    // Divided without any offset, a face looks as before: the same texture without seams, the same light at its corners and the same grid.
    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR4, EditorMode.FaceEdit)]
    [DataRow(TRVersion.Game.TR4, EditorMode.Lighting)]
    [DataRow(TRVersion.Game.TombEngine, EditorMode.Lighting)]
    public void AFaceThatIsOnlyDividedLooksTheSame(TRVersion.Game version, EditorMode mode)
    {
        Level level = CreateLevel(version);
        Room room = level.Rooms[0];

        using IRhiDevice device = CreateDevice();
        using var view = new View(device, level);

        byte[] plain = view.Draw(mode);
        AddToFloor(room, static (_, _) => Grid(coversFace: true));
        view.Renderer.InvalidateRoom(room);
        byte[] divided = view.Draw(mode);

        WritePictures([plain, divided], $"added-faces-divided-{version}-{mode}.png");
        Assert.AreEqual((room.NumXSectors - 2) * (room.NumZSectors - 2) * Parts * Parts, room.Added!.Faces.Count);
        AssertClose(plain, divided, 0.01);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void AHillHidesTheFloorBehindIt_AndTheGeometryViewShowsTheFloor()
    {
        Level level = CreateLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];

        using IRhiDevice device = CreateDevice();
        using var view = new View(device, level);

        (byte[] Texture, byte[] Geometry) plain = (view.Draw(EditorMode.FaceEdit), view.Draw(EditorMode.Geometry));
        AddToFloor(room, static (x, z) => Hill(x, z));
        view.Renderer.InvalidateRoom(room);
        (byte[] Texture, byte[] Geometry) hill = (view.Draw(EditorMode.FaceEdit), view.Draw(EditorMode.Geometry));

        WritePictures([plain.Texture, hill.Texture, hill.Geometry], "added-faces-hill.png");
        Assert.IsTrue(CountDifferences(plain.Texture, hill.Texture) > ImageSize * ImageSize / 20);
        CollectionAssert.AreEqual(plain.Geometry, hill.Geometry);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnAnimatedFaceThatIsDividedShowsTheSameFrames(TRVersion.Game version)
    {
        Level level = AnimatedLevel.Create(version);
        Room room = level.Rooms[0];
        AnimatedLevel.Paint(room, AnimatedLevel.GetFrame(level, 0));

        using IRhiDevice device = CreateDevice();
        using var view = new View(device, level);

        TimeSpan?[] times = [null, TimeSpan.FromSeconds(0.5 / 6.0), TimeSpan.FromSeconds(1.5 / 6.0), TimeSpan.FromSeconds(2.5 / 6.0)];
        byte[][] plain = [.. times.Select(time => view.Draw(EditorMode.FaceEdit, time))];

        foreach (Sector sector in room.Sectors)
            sector.Looks.AddFaces(Grid(coversFace: true));

        room.Rebuild(relight: true);
        view.Renderer.InvalidateRoom(room);
        byte[][] divided = [.. times.Select(time => view.Draw(EditorMode.FaceEdit, time))];

        WritePictures([.. plain, .. divided], $"added-faces-animated-{version}.png");

        for (int i = 0; i < times.Length; i++)
            AssertClose(plain[i], divided[i], 0.05);

        Assert.IsTrue(CountDifferences(divided[1], divided[2]) > ImageSize * ImageSize / 10, "The frames differ.");
        AssertNoValidationErrors(device);
    }

    // Every kind of face, texture, blend mode and light at once. The renderer counts the vertices before it writes them, and both have to agree.
    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void EveryFaceIsWrittenOnce(TRVersion.Game version)
    {
        for (int seed = 0; seed < 6; seed++)
        {
            Level level = Level.CreateSimpleLevel(version);
            var random = new RandomRooms(seed, 2);
            var added = new RandomAddedFaces(seed);
            Texture[] textures = [CreateTexture(level), CreateTexture(level)];
            Room room = random.Create(level, 0, 0);

            foreach (Sector sector in room.Sectors)
            {
                random.Texture(sector, textures);
                added.Fill(sector, textures);
            }

            room.Properties.AmbientLight = new Vector3(1.3f);
            room.Rebuild(relight: true);

            Assert.IsTrue(room.Added!.Faces.Any(static face => face.CornerCount == 3) && room.Added.Faces.Any(static face => face.CornerCount == 4), "Triangles and quads");

            var device = new RecordingDevice();
            LevelRenderer.RoomVertex[] vertices = Write(device, level, room, EditorMode.FaceEdit);
            int expected = 0;

            foreach (RoomFace face in room.Drawn.Faces)
            {
                TextureArea texture = room.Drawn.TextureOf(face);
                expected += room.Added.Covers(face.Id) ? 0 : face.VertexCount * (texture.DoubleSided ? 2 : 1);
            }

            foreach (AddedRoomFace face in room.Added.Faces)
                expected += (face.CornerCount - 2) * 3 * (room.Added.TextureOf(face).DoubleSided ? 2 : 1);

            Assert.AreEqual(expected, vertices.Length, $"Seed {seed}");

            // The light above 1.0 comes a second time.
            Assert.IsTrue(Write(new RecordingDevice(), level, room, EditorMode.Lighting).Length >= expected);
        }
    }

    [TestMethod]
    public void ARoomWhoseGroupsWereTakenAwayIsDrawnAsBefore_AndTheGeometryViewNeverChanges()
    {
        Level level = CreateLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];
        EditorMode[] modes = [EditorMode.Geometry, EditorMode.FaceEdit, EditorMode.Lighting];
        byte[][] before = [.. modes.Select(Draw)];

        AddToFloor(room, static (x, z) => Hill(x, z));
        byte[][] during = [.. modes.Select(Draw)];

        foreach (Sector sector in room.Sectors)
            sector.Looks.RemoveAddedFaces(static _ => true);

        room.Rebuild(relight: true);
        byte[][] after = [.. modes.Select(Draw)];

        CollectionAssert.AreEqual(before[0], during[0]);

        for (int i = 0; i < modes.Length; i++)
            CollectionAssert.AreEqual(before[i], after[i], modes[i].ToString());

        Assert.AreNotEqual(before[1].Length, during[1].Length);

        byte[] Draw(EditorMode mode)
            => MemoryMarshal.AsBytes(Write(new RecordingDevice(), level, room, mode).AsSpan()).ToArray();
    }

    // The sides of a block as large as the sector have one line of the texture, which is the edge of it. The corners of a part that a group tool cut out are rounded, so the line can be a little outside and a little slanted. A skewed texture can reach out by whole pixels.
    [TestMethod]
    [DataRow(0.0f, 0.0f)]
    [DataRow(0.00002f, 0.0f)]
    [DataRow(0.00004f, 0.00002f)]
    [DataRow(2.0f, 0.0f)]
    public void ASideThatStandsAtTheBorderOfTheSectorShowsTheEdgeOfTheTexture(float rounding, float slant)
    {
        Level level = CreateLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];
        Sector sector = room.Sectors[10, 10];
        TextureArea part = sector.GetFaceTexture(SectorFace.Floor);

        part.TexCoord1 += new Vector2(-slant, slant);
        part.TexCoord3 += new Vector2(slant, -slant);
        part.ParentArea = part.GetRect().Inflate(-rounding);
        sector.SetFaceTexture(SectorFace.Floor, part);
        room.Rebuild(relight: true);

        LevelRenderer.RoomVertex[] floor = Draw();

        sector.Looks.AddFaces(new AddedFaceGroup("test.faces", s_floor,
            [new(0, 1024), new(1024, 1024), new(1024, 0), new(0, 0), new(0, 1024) { OffsetY = 512 }, new(1024, 1024) { OffsetY = 512 }, new(1024, 0) { OffsetY = 512 }, new(0, 0) { OffsetY = 512 }],
            [new(4, 5, 6, 7), new(7, 6, 2, 3), new(5, 4, 0, 1), new(4, 7, 3, 0), new(6, 5, 1, 2)]));

        room.Rebuild(relight: true);
        LevelRenderer.RoomVertex[] block = Draw();

        Assert.AreEqual(floor.Length * 6, block.Length);
        Assert.IsTrue(block.All(ShowsTheTexture), string.Join(' ', block.Select(static vertex => (vertex.UvU, vertex.UvV))));

        // A texture beside the area that it should be a part of touches it too, and that is a fault.
        TextureArea outside = sector.GetFaceTexture(SectorFace.Floor);
        outside.ParentArea = new Rectangle2(64.0f, 0.0f, 128.0f, 64.0f);
        sector.Looks.RemoveAddedFaces(static _ => true);
        sector.SetFaceTexture(SectorFace.Floor, outside);
        room.Rebuild(relight: true);

        Assert.IsFalse(Draw().All(ShowsTheTexture));

        // Without the ceiling of the sector.
        LevelRenderer.RoomVertex[] Draw()
            => [.. Write(new RecordingDevice(), level, room, EditorMode.FaceEdit).Where(static vertex => ((vertex.Layer >> 8) & 0xFF) == 10 && ((vertex.Layer >> 20) & 0xFF) == 10 && vertex.Position.Y < 1024.0f)];

        bool ShowsTheTexture(LevelRenderer.RoomVertex vertex)
            => (vertex.Layer & 0xFF) == (floor[0].Layer & 0xFF) && vertex.UvU >= floor.Min(static corner => corner.UvU) && vertex.UvU <= floor.Max(static corner => corner.UvU)
                && vertex.UvV >= floor.Min(static corner => corner.UvV) && vertex.UvV <= floor.Max(static corner => corner.UvV);
    }

    // The atlas would run out of space if each of the many parts had its own one.
    [TestMethod]
    public void AllPartsOfAFaceShareItsPlaceInTheAtlas()
    {
        Level level = CreateLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];
        AddToFloor(room, static (_, _) => Grid(coversFace: true));

        TextureAtlas.TexRegion[] regions =
        [
            .. AddedRoomTriangles.Get(room.Added!).Where(static triangle => triangle.InAtlas.Texture is LevelTexture).Select(static triangle => TextureAtlas.TryComputeRegion(triangle.InAtlas.Texture, [triangle.InAtlas.TexCoord0, triangle.InAtlas.TexCoord1, triangle.InAtlas.TexCoord2], out TextureAtlas.TexRegion region)
                ? region : throw new InvalidOperationException()).Distinct()
        ];

        Assert.AreEqual(1, regions.Length);
    }

    [TestMethod]
    public void AClickOnAHillHitsTheFloorBelowIt()
    {
        Level level = CreateLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];
        var ray = new Ray(new Vector3(9.5f * Level.SectorSizeUnit, 3000.0f, 9.3f * Level.SectorSizeUnit), -Vector3.UnitY);

        float? plain = room.RoomPicker.RayIntersectsGeometry(ray)?.Distance;
        AddToFloor(room, static (x, z) => Hill(x, z));

        Assert.AreEqual(3000.0f, plain);
        Assert.AreEqual(plain, room.RoomPicker.RayIntersectsGeometry(ray)?.Distance);
    }

    // The room lies behind the camera, but its tower reaches into the view.
    [TestMethod]
    public void ARoomWhoseAddedFacesReachIntoTheViewIsDrawn()
    {
        Level level = CreateLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];
        var visibility = new RoomVisibility();
        Vector3 camera = room.WorldPos + new Vector3(4096.0f, 20000.0f, -4096.0f);
        Matrix4x4 projection = Matrix4x4.CreateLookAtLeftHanded(camera, camera + Vector3.UnitZ, Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(0.5f, 1.0f, 1.0f, 50000.0f);

        Assert.AreEqual(0, Visible().Length);
        Vector3 center = visibility.GetWorldCenter(room);

        room.Sectors[4, 4].Looks.AddFaces(new AddedFaceGroup("test.faces", s_floor, [new(0, 0), new(1024, 0), new(512, 512) { OffsetY = 20000 }], [new(0, 2, 1)]));
        room.Rebuild(relight: true);

        CollectionAssert.AreEqual(new[] { room }, Visible());
        Assert.AreEqual(center, visibility.GetWorldCenter(room), "The label of the room stays.");

        Room[] Visible()
        {
            visibility.Collect(level, room, true, false, 0, Vector3.Zero);
            return visibility.CullAndSort(projection, camera).ToArray();
        }
    }

    // Each row says which face the renderer hands over last where the floor and one or two sets lie at one place, and which one the search finds. The search knows nothing of the textures, so with
    // holes and blending it can find another one.
    [TestMethod]
    [DataRow("Solid", "Solid", false, null, false, "First", "First")]
    [DataRow("Holes", "Holes", false, null, false, "First", "First")]
    [DataRow("Holes", "Solid", false, null, false, "Floor", "First")]
    [DataRow("Blended", "Holes", false, null, false, "Floor", "First")]
    [DataRow("Invisible", "Same", false, null, false, "First", "First")]
    [DataRow("Solid", "Solid", true, "Solid", false, "Second", "Second")]
    [DataRow("Solid", "Solid", false, "Solid", true, "Second", "Second")]
    [DataRow("Solid", "Solid", false, "Solid", false, "Second", "Second")]
    [DataRow("Solid", "Holes", false, "Holes", false, "Second", "Second")]
    [DataRow("Solid", "Holes", false, "Solid", false, "First", "Second")]
    [DataRow("Solid", "Holes", true, "Solid", false, "First", "Second")]
    [DataRow("Solid", "Blended", false, "Holes", false, "First", "Second")]
    [DataRow("Solid", "Holes", false, "Blended", false, "Second", "Second")]
    [DataRow("Invisible", "Solid", false, "Same", false, "First", "Second")]
    public void OfFacesAtOnePlace_TheOneThatWasAddedLastIsHit(string floor, string first, bool firstCovers, string? second, bool secondCovers, string drawn, string expected)
    {
        Level level = CreateLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];
        Sector sector = room.Sectors[5, 5];
        Texture picture = CreateTexture(level);

        // The right half of the picture has holes.
        for (int y = 0; y < 64; y += 2)
            picture.Image.SetPixel(100, y, 0, 0, 0, 0);

        sector.SetFaceTexture(SectorFace.Floor, CreateLook(floor));

        // The order of drawing does not depend on the heights, which tell the faces apart here.
        Place(firstHeight: 16, secondHeight: 32);

        float last = Write(new RecordingDevice(), level, room, EditorMode.FaceEdit)
            .Last(static vertex => ((vertex.Layer >> 8) & 0xFF) == 5 && ((vertex.Layer >> 20) & 0xFF) == 5 && vertex.Position.Y < 1024.0f).Position.Y;

        Assert.AreEqual(drawn switch { "First" => 16.0f, "Second" => 32.0f, _ => 0.0f }, last, "What is drawn.");

        Place(firstHeight: 0, secondHeight: 0);

        // Slanted rays give distances that are rounded in different ways.
        for (int along = 30; along < 1024; along += 87)
        {
            var place = new Vector3((5 * 1024) + along, 0.0f, (5 * 1024) + (along * 7 % 1000) + 12);
            var start = new Vector3(3000.0f + along, 900.0f, 4100.0f);

            DrawnFaceHit hit = DrawnFacePicker.Pick(room, new Ray(start, Vector3.Normalize(place - start)), float.PositiveInfinity, withLoose: true)!.Value;

            Assert.AreEqual(expected, hit.Added?.Group.Name ?? "Floor", $"What is hit at {place}.");
            Assert.AreEqual(Vector3.Distance(start, place), hit.Distance, 0.1f);
        }

        void Place(short firstHeight, short secondHeight)
        {
            sector.Looks.AddFaces(CreateSet("First", first, firstCovers, firstHeight));

            if (second is not null)
                sector.Looks.AddFaces(CreateSet("Second", second, secondCovers, secondHeight));

            room.Rebuild(relight: true);
        }

        // A set that covers the floor has many small faces, and a loose one a single one.
        AddedFaceGroup CreateSet(string name, string look, bool covers, short height)
        {
            AddedFaceGroup grid = Grid(covers, (_, _) => height, covers ? Parts : 1);

            return new AddedFaceGroup(grid.ExtensionId, grid.Target, grid.Corners, grid.Faces, [.. grid.Faces.Select(_ => CreateLook(look))]) { Name = name, CoversFace = covers };
        }

        TextureArea CreateLook(string look)
        {
            // A set without a texture of its own shows that of the floor.
            if (look == "Same")
                return TextureArea.None;

            float left = look == "Holes" ? 64.0f : 0.0f;

            return new TextureArea
            {
                Texture = look == "Invisible" ? TextureInvisible.Instance : picture,
                BlendMode = look == "Blended" ? BlendMode.Additive : BlendMode.Normal,
                TexCoord0 = new Vector2(left, 0.0f),
                TexCoord1 = new Vector2(left + 64.0f, 0.0f),
                TexCoord2 = new Vector2(left + 64.0f, 64.0f),
                TexCoord3 = new Vector2(left, 64.0f)
            };
        }
    }

    private static LevelRenderer.RoomVertex[] Write(RecordingDevice device, Level level, Room room, EditorMode mode)
    {
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        renderer.RenderFrame(device, CreateScene(level, room, mode, null), [room]);

        return MemoryMarshal.Cast<byte, LevelRenderer.RoomVertex>(device.Written("Room:" + room.Name)).ToArray();
    }

    private static RenderScene CreateScene(Level level, Room room, EditorMode mode, TimeSpan? time)
    {
        var camera = new ArcBallCamera(room.WorldPos + room.GetLocalCenter(), 0.7f, 0.6f, -1.57f, 1.57f, 9 * Level.SectorSizeUnit, 10, 1000000, 0.9f);

        return new RenderScene(level, camera, new System.Drawing.Size(ImageSize, ImageSize), camera.GetViewProjectionMatrix(ImageSize, ImageSize), room,
            SectorRegion.Empty, SectorSelection.None.Bounds, ArrowType.EntireFace, new SectorColoringInfo(ColorScheme.Default), false, false, false, false, false, false, false,
            false, false, false, false, mode, 1.5f / 1024.0f, animationTime: time);
    }

    private static void AddToFloor(Room room, Func<int, int, AddedFaceGroup> create)
    {
        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
                room.Sectors[x, z].Looks.AddFaces(create(x, z));
        }

        room.Rebuild(relight: true);
    }

    private static AddedFaceGroup Grid(bool coversFace, Func<int, int, short>? height = null, int parts = Parts)
    {
        int step = AddedFaceCorner.PlaceSize / parts;
        IEnumerable<AddedFaceCorner> corners = from up in Enumerable.Range(0, parts + 1)
                                               from along in Enumerable.Range(0, parts + 1)
                                               select new AddedFaceCorner((ushort)(along * step), (ushort)(up * step)) { OffsetY = height?.Invoke(along * step, up * step) ?? 0 };

        IEnumerable<AddedFacePolygon> faces = from row in Enumerable.Range(0, parts)
                                              from column in Enumerable.Range(0, parts)
                                              let lower = (row * (parts + 1)) + column
                                              let upper = lower + parts + 1
                                              select new AddedFacePolygon((ushort)upper, (ushort)(upper + 1), (ushort)(lower + 1), (ushort)lower);

        return new AddedFaceGroup("test.faces", s_floor, [.. corners], [.. faces]) { CoversFace = coversFace };
    }

    // One round hill in the middle of the room.
    private static AddedFaceGroup Hill(int x, int z)
        => Grid(coversFace: true, (along, up) =>
        {
            float distance = Vector2.Distance(new Vector2(x + (along / 1024.0f), z + (up / 1024.0f)), new Vector2(10.0f));
            return (short)(1500.0f * MathF.Max(1.0f - (distance * distance / 36.0f), 0.0f));
        });

    private static Level CreateLevel(TRVersion.Game version)
    {
        Level level = Level.CreateSimpleLevel(version);
        Room room = level.Rooms[0];
        Texture texture = CreateTexture(level);

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                // Some without a texture show the grid.
                if (x == 2)
                    continue;

                room.Sectors[x, z].SetFaceTexture(SectorFace.Floor, new TextureArea
                {
                    Texture = texture,
                    TexCoord0 = Vector2.Zero,
                    TexCoord1 = new Vector2(64.0f, 0.0f),
                    TexCoord2 = new Vector2(64.0f, 64.0f),
                    TexCoord3 = new Vector2(0.0f, 64.0f)
                });
            }
        }

        room.Rebuild(relight: true);
        return level;
    }

    private static LevelTexture CreateTexture(Level level)
    {
        ImageC image = ImageC.CreateNew(128, 128);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
                image.SetPixel(x, y, (byte)(80 + (x % 64 * 2)), (byte)(60 + (y % 64 * 2)), (byte)(((x / 8) + (y / 8)) % 2 * 120), 255);
        }

        var texture = new PictureTexture(level.Settings, image);
        level.Settings.Textures.Add(texture);

        return texture;
    }

    // Reading a picture file needs Windows, so the test hands over the picture.
    private sealed class PictureTexture : LevelTexture
    {
        public PictureTexture(LevelSettings settings, ImageC image) : base(settings, $"picture{settings.Textures.Count}.png")
            => Image = image;
    }

    // The edges of the triangles can round another way.
    private static void AssertClose(byte[] expected, byte[] actual, double share)
    {
        int differences = CountDifferences(expected, actual);
        Assert.IsTrue(differences <= ImageSize * ImageSize * share, $"{differences} pixels differ.");
    }

    // Pixels whose colors are further apart than the rounding of the shader.
    private static int CountDifferences(byte[] first, byte[] second)
    {
        const int Tolerance = 6;
        int count = 0;

        for (int i = 0; i < first.Length; i += 4)
        {
            if (int.Abs(first[i] - second[i]) > Tolerance || int.Abs(first[i + 1] - second[i + 1]) > Tolerance || int.Abs(first[i + 2] - second[i + 2]) > Tolerance)
                count++;
        }

        return count;
    }

    // With the variable TOMBEDITOR_RENDER_DIR the pictures are written below each other to its folder, so they can be looked at.
    private static void WritePictures(IReadOnlyList<byte[]> pictures, string fileName)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_RENDER_DIR") is not { Length: > 0 } folder)
            return;

        Directory.CreateDirectory(folder);
        ImageC.FromByteArray([.. pictures.SelectMany(static picture => picture)], ImageSize, ImageSize * pictures.Count).SaveToFile(Path.Combine(folder, fileName));
    }

    private sealed class View(IRhiDevice device, Level level) : IDisposable
    {
        private readonly OffscreenSurface _surface = new(device, ImageSize, ImageSize, antialias: false);

        public LevelRenderer Renderer { get; } = new(device, new WadSceneGeometry());

        public byte[] Draw(EditorMode mode, TimeSpan? time = null)
            => _surface.Draw(new Vector4(0.0f, 0.0f, 0.4f, 1.0f), commands => Renderer.RenderFrame(commands, CreateScene(level, level.Rooms[0], mode, time), [level.Rooms[0]]));

        public void Dispose()
        {
            _surface.Dispose();
            Renderer.Dispose();
        }
    }
}
