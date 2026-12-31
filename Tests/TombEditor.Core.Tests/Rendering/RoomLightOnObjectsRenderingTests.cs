using System.Numerics;
using TestSupport;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>The light of the room lights on objects in the lighting view.</summary>
[TestClass]
public sealed class RoomLightOnObjectsRenderingTests
{
    private const int ImageSize = 64;
    private const float HalfSize = 512.0f;
    private const byte Texel = 100;

    // The light words of 5 bits, and the steps in which the shader draws them.
    private const float Tolerance = 5.0f;

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR2, false)]
    [DataRow(TRVersion.Game.TR3X, false)]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TombEngine, false)]
    [DataRow(TRVersion.Game.TR3X, true)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void AnObjectHasTheLightOfItsPlace_AsTheEngineDrawsIt(TRVersion.Game version, bool isImported)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        foreach (float ambient in new[] { 0.25f, 0.9f })
        {
            (Room room, PositionBasedObjectInstance instance, LightInstance light) = CreateLevel(version, isImported);
            room.Properties.AmbientLight = new Vector3(ambient);

            Picture lit = Draw(surface, renderer, room);

            Assert.AreEqual(Expected(version, LightAt(instance, isRight: false)), lit.Left, Tolerance, $"Left, {ambient}");
            Assert.AreEqual(Expected(version, LightAt(instance, isRight: true)), lit.Right, Tolerance, $"Right, {ambient}");

            // The light stands at the right edge. Some engines draw little or nothing of a light above 1.0.
            Assert.IsTrue(ambient > 0.5f || lit.Right > lit.Left + 20.0f, $"{lit}");

            light.Enabled = false;
            Picture dark = Draw(surface, renderer, room);

            Assert.AreEqual(Expected(version, new Vector3(ambient)), dark.Left, Tolerance);
            Assert.AreEqual(dark.Left, dark.Right, 1.0f);
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void OnlyTheLightingViewWithRealTintsAndTheSwitchOn_ShowsIt()
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        foreach (bool isImported in new[] { false, true })
        {
            (Room room, PositionBasedObjectInstance instance, _) = CreateLevel(TRVersion.Game.TombEngine, isImported);

            Assert.IsTrue(HasFade(Draw(surface, renderer, room)));
            Assert.IsFalse(HasFade(Draw(surface, renderer, room, isOn: false)));
            Assert.IsFalse(HasFade(Draw(surface, renderer, room, realTint: false)));
            Assert.IsFalse(HasFade(Draw(surface, renderer, room, mode: EditorMode.FaceEdit)));
            Assert.IsFalse(HasFade(Draw(surface, renderer, room, highlighted: instance)), "A selected object has the color of the selection.");
            Assert.IsTrue(HasFade(Draw(surface, renderer, room)));

            if (instance is ImportedGeometryInstance geometry)
                geometry.LightingModel = ImportedGeometryLightingModel.NoLighting;
            else
                RemoveLights(room);

            Assert.IsFalse(HasFade(Draw(surface, renderer, room)));
        }

        AssertNoValidationErrors(device);

        static void RemoveLights(Room room)
        {
            foreach (LightInstance light in room.Objects.OfType<LightInstance>().ToList())
                room.RemoveObject(room.Level, light);
        }
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AMoveableHasTheLightOfTheGame(TRVersion.Game version)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        (Room room, PositionBasedObjectInstance instance, LightInstance light) = CreateLevel(version, CreateMoveable);
        light.IsDynamicallyUsed = true;

        Picture lit = Draw(surface, renderer, room);

        Assert.AreEqual(Expected(version, GameLightAt(instance, isRight: false)), lit.Left, Tolerance);
        Assert.AreEqual(Expected(version, GameLightAt(instance, isRight: true)), lit.Right, Tolerance);

        light.IsDynamicallyUsed = false;
        Picture dark = Draw(surface, renderer, room);

        Assert.IsTrue(lit.Right > dark.Right + 5.0f, $"{lit} {dark}");
        Assert.AreEqual(dark.Left, dark.Right, 1.0f);

        light.IsDynamicallyUsed = true;
        Assert.IsTrue(dark.Right + 5.0f < Draw(surface, renderer, room).Right);
        Assert.AreEqual(255.0f * Texel / 255.0f * 0.25f, Draw(surface, renderer, room, isOn: false).Right, Tolerance, "The ambient light alone.");
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void AMeshThatTheGameDoesNotLight_LooksTheSameWithTheSwitch()
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        // A moveable of TR4 whose colors are in its mesh, with and without a tint of its own, and a static mesh.
        AssertSame(TRVersion.Game.TR4, CreateMoveable, static mesh => mesh.LightingType = WadMeshLightingType.VertexColors, tint: 1.0f);
        AssertSame(TRVersion.Game.TR4, CreateMoveable, static mesh => mesh.LightingType = WadMeshLightingType.VertexColors, tint: 0.5f);
        AssertSame(TRVersion.Game.TombEngine, CreateMoveable, static mesh => mesh.LightingType = WadMeshLightingType.VertexColors, tint: 0.5f);
        AssertSame(TRVersion.Game.TR4, CreateStatic, static _ => { }, tint: 1.0f);

        (Room room, _, _) = CreateLevel(TRVersion.Game.TombEngine, CreateStatic);
        Assert.IsTrue(HasFade(Draw(surface, renderer, room)), "TombEngine lights a static mesh with normals.");
        AssertNoValidationErrors(device);

        void AssertSame(TRVersion.Game version, Func<Level, ImageC, PositionBasedObjectInstance> createObject, Action<WadMesh> change, float tint)
        {
            (Room room, PositionBasedObjectInstance instance, _) = CreateLevel(version, createObject);

            change(MeshOf(instance));
            ((IColorable)instance).Color = new Vector3(tint);

            Picture off = Draw(surface, renderer, room, isOn: false);
            Picture on = Draw(surface, renderer, room);

            Assert.IsTrue(off.Left > 10.0f);
            Assert.AreEqual(off.Left, on.Left, 1.0f, $"{version} {instance} {tint}");
            Assert.AreEqual(off.Right, on.Right, 1.0f, $"{version} {instance} {tint}");
        }
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void TombEngineLightsTheBackOfAFaceByItself()
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        (Room room, PositionBasedObjectInstance instance, _) = CreateLevel(TRVersion.Game.TombEngine, isImported: true, doubleSided: true);
        Picture front = Draw(surface, renderer, room);

        // Turned over, the light shines on its back.
        ((ImportedGeometryInstance)instance).Roll = 180.0f;
        Picture back = Draw(surface, renderer, room);

        Assert.IsTrue(front.Right > 40.0f, $"{front}");
        Assert.AreEqual(front.Right, back.Right, Tolerance, "The back has the light that shines on it.");
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void AnObjectKeepsItsOldLightUntilTheNewOneIsReady()
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        (Room room, _, LightInstance light) = CreateLevel(TRVersion.Game.TombEngine, isImported: true);
        Picture before = DrawUntilFinished();

        light.Enabled = false;
        Picture dark = DrawUntilFinished();
        light.Enabled = true;

        Assert.IsTrue(before.Right > dark.Right + 20.0f);
        Assert.AreEqual(before, DrawUntilFinished());
        AssertNoValidationErrors(device);

        Picture DrawUntilFinished()
        {
            for (int i = 0; i < 100; i++)
            {
                Picture picture = Draw(surface, renderer, room);

                if (!renderer.HasUnfinishedLight)
                    return picture;
            }

            throw new AssertFailedException("The light is never finished.");
        }
    }

    private static bool HasFade(Picture picture)
        => MathF.Abs(picture.Left - picture.Right) > 5.0f;

    private static WadMesh MeshOf(PositionBasedObjectInstance instance)
    {
        LevelSettings settings = instance.Room.Level.Settings;

        return instance is MoveableInstance moveable
            ? settings.WadTryGetMoveable(moveable.WadObjectId)!.Bones[0].Mesh
            : settings.WadTryGetStatic(((StaticInstance)instance).WadObjectId)!.Mesh;
    }

    // The light that the game gives the middle of a side of a moveable.
    private static Vector3 GameLightAt(PositionBasedObjectInstance instance, bool isRight)
    {
        LightRules rules = instance.Room.Level.Settings.Engine.Lights;
        WadMesh mesh = MeshOf(instance);
        var model = new LitModel([new LitModel.Part(mesh, Matrix4x4.Identity, isLitByNormals: true)], Vector3.Zero);
        var colors = new Vector3[mesh.VertexPositions.Count];

        GameVertexLight.OfMoveable((MoveableInstance)instance, model, new RoomGameLights(instance.Room, rules))!.Calculate(0, colors);

        Vector3[] side = [.. colors.Where((_, vertex) => mesh.VertexPositions[vertex].X > 0.0f == isRight)];
        return side.Aggregate(Vector3.Zero, (sum, color) => sum + color) / side.Length;
    }

    // A texel with the light of one channel, as the engine draws it.
    private static float Expected(TRVersion.Game version, Vector3 light)
    {
        const float texel = Texel / 255.0f;

        return 255.0f * version switch
        {
            TRVersion.Game.TR2 => texel * MathF.Min(light.X, 1.0f),
            TRVersion.Game.TR2X => texel * MathF.Min(light.X, 1.5f),
            TRVersion.Game.TR4 or TRVersion.Game.TR5 => (texel * MathF.Min(light.X, 1.0f)) + (MathF.Max(light.X - 1.0f, 0.0f) * 64.0f / 255.0f),
            _ => texel * light.X
        };
    }

    // The light in the middle between the two corners of a side.
    private static Vector3 LightAt(PositionBasedObjectInstance instance, bool isRight)
    {
        var roomLight = new RoomLightState(instance.Room);
        ObjectVertexLight? light;
        List<Vector3> positions;

        if (instance is ImportedGeometryInstance geometry)
        {
            light = ObjectVertexLight.OfImported(geometry, geometry.Model.LoadedModel!, roomLight);
            positions = [.. geometry.Model.LoadedModel!.Meshes[0].Vertices.Select(vertex => vertex.Position)];
        }
        else
        {
            WadMesh mesh = instance.Room.Level.Settings.WadTryGetStatic(((StaticInstance)instance).WadObjectId).Mesh;
            light = ObjectVertexLight.OfStatic((StaticInstance)instance, mesh, roomLight);
            positions = mesh.VertexPositions;
        }

        var colors = new Vector3[light!.VertexCount];
        light.Calculate(0, colors);
        light.Join(colors, earlier: null);

        Vector3[] side = [.. colors.Where((_, vertex) => positions[vertex].X > 0.0f == isRight).Distinct()];
        return side.Aggregate(Vector3.Zero, (sum, color) => sum + color) / side.Length;
    }

    // Draws the object from above, one pixel for 16 units, and reads it near its left and its right edge.
    private static Picture Draw(OffscreenSurface surface, LevelRenderer renderer, Room room, bool isOn = true, bool realTint = true, EditorMode mode = EditorMode.Lighting, ObjectInstance? highlighted = null)
    {
        Vector3 target = room.WorldPos + new Vector3(3.5f * Level.SectorSizeUnit, 512.0f, 3.5f * Level.SectorSizeUnit);
        var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        Matrix4x4 projection = Matrix4x4.CreateLookAtLeftHanded(target + (Vector3.UnitY * 512.0f), target, Vector3.UnitZ)
            * Matrix4x4.CreateOrthographicLeftHanded(HalfSize * 2.0f, HalfSize * 2.0f, 1, 1024);
        var scene = new RenderScene(room.Level, camera, new System.Drawing.Size(ImageSize, ImageSize), projection, room,
            default, new RectangleInt2(-1, -1, -1, -1), default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
            true, true, true, false, false, false, false, mode, 0.0f, highlighted: highlighted is null ? null : HighlightedObjects.Create(highlighted), selectionTint: Vector4.One,
            showRealTintForObjects: realTint, showRoomLightsOnObjects: isOn);

        byte[] picture = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));

        return new Picture(Pixel(1), Pixel(ImageSize - 2));

        float Pixel(int x)
            => picture[(((ImageSize / 2 * ImageSize) + x) * 4) + 2];
    }

    // A quad that fills the picture, over the floor of a room, with a light over its right edge.
    private static (Room Room, PositionBasedObjectInstance Instance, LightInstance Light) CreateLevel(TRVersion.Game version, bool isImported, bool doubleSided = false)
        => CreateLevel(version, isImported ? (level, image) => CreateImported(level, image, doubleSided) : CreateMergedStatic);

    private static (Room Room, PositionBasedObjectInstance Instance, LightInstance Light) CreateLevel(TRVersion.Game version, Func<Level, ImageC, PositionBasedObjectInstance> createObject)
    {
        Level level = Level.CreateSimpleLevel(version);
        Room room = level.Rooms[0];
        ImageC image = ImageC.CreateNew(64, 64);
        image.Fill(new ColorC(Texel, Texel, Texel));

        var middle = new Vector3(3.5f * Level.SectorSizeUnit, 512.0f, 3.5f * Level.SectorSizeUnit);
        var light = new LightInstance(LightType.Point) { Position = middle + new Vector3(HalfSize, 512.0f, 0.0f), Color = Vector3.One, Intensity = 0.7f, InnerRange = 0.6f, OuterRange = 1.5f };

        room.Properties.AmbientLight = new Vector3(0.25f);
        room.AddObject(level, light);

        PositionBasedObjectInstance instance = createObject(level, image);

        instance.Position = middle;
        room.AddObject(level, instance);
        return (room, instance, light);
    }

    private static StaticInstance CreateMergedStatic(Level level, ImageC image)
    {
        level.Settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(1, true, false, false, false, level.Settings));
        return CreateStatic(level, image);
    }

    private static StaticInstance CreateStatic(Level level, ImageC image)
    {
        var item = new WadStatic(new WadStaticId(1)) { Mesh = CreateQuad(image) };
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        wad.Statics.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        return new StaticInstance { WadObjectId = item.Id };
    }

    private static MoveableInstance CreateMoveable(Level level, ImageC image)
    {
        var item = new WadMoveable(new WadMoveableId(50));
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        item.Bones.Add(new WadBone { Mesh = CreateQuad(image) });
        wad.Moveables.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        return new MoveableInstance { WadObjectId = item.Id };
    }

    private static WadMesh CreateQuad(ImageC image)
    {
        var mesh = new WadMesh();

        foreach ((float x, float z) in new[] { (-HalfSize, HalfSize), (HalfSize, HalfSize), (HalfSize, -HalfSize), (-HalfSize, -HalfSize) })
        {
            mesh.VertexPositions.Add(new Vector3(x, 0.0f, z));
            mesh.VertexNormals.Add(Vector3.UnitY);
        }

        mesh.Polys.Add(new WadPolygon
        {
            Shape = WadPolygonShape.Quad,
            Index0 = 0,
            Index1 = 1,
            Index2 = 2,
            Index3 = 3,
            Texture = new TextureArea { Texture = new WadTexture(image), TexCoord0 = Vector2.Zero, TexCoord1 = new Vector2(64, 0), TexCoord2 = new Vector2(64, 64), TexCoord3 = new Vector2(0, 64) }
        });

        return mesh;
    }

    private static ImportedGeometryInstance CreateImported(Level level, ImageC image, bool doubleSided)
    {
        var geometry = new ImportedGeometry();
        DirectoryInfo folder = Directory.CreateTempSubdirectory();

        try
        {
            string path = Path.Combine(folder.FullName, "quad.obj");
            string material = doubleSided ? "TeOpDS_Gray" : "Gray";

            image.SaveToFile(Path.Combine(folder.FullName, "gray.png"));
            File.WriteAllText(Path.Combine(folder.FullName, "quad.mtl"), $"newmtl {material}\nmap_Kd gray.png\n");
            File.WriteAllText(path, FormattableString.Invariant($"""
                mtllib quad.mtl
                o Quad
                usemtl {material}
                v {-HalfSize} 0 {HalfSize}
                v {HalfSize} 0 {HalfSize}
                v {HalfSize} 0 {-HalfSize}
                v {-HalfSize} 0 {-HalfSize}
                vt 0 0
                vt 1 0
                vt 1 1
                vt 0 1
                vn 0 1 0
                f 1/1/1 2/2/1 3/3/1 4/4/1
                """));

            ImportedGeometryInfo info = ImportedGeometryInfo.Default;
            info.Path = path;
            info.FlipZ = false;
            geometry.Update(level.Settings, [], info);
        }
        finally
        {
            folder.Delete(true);
        }

        Assert.IsNotNull(geometry.LoadedModel, geometry.LoadException?.ToString());
        level.Settings.ImportedGeometries.Add(geometry);
        return new ImportedGeometryInstance { Model = geometry, LightingModel = ImportedGeometryLightingModel.CalculateFromLightsInRoom };
    }

    private readonly record struct Picture(float Left, float Right);
}
