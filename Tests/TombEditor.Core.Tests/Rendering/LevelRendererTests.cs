using System.Numerics;
using System.Runtime.InteropServices;
using TestSupport;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Seams;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

[TestClass]
[TestCategory("LevelRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public sealed class LevelRendererTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void OverlappingAdditiveStaticsRespectOpaqueSelectionAndDepth(bool nearFirst)
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = room.GetLocalCenter();

        StaticInstance AddStatic(uint id, ImageC image, float depth)
        {
            var item = new WadStatic(new WadStaticId(id)) { Mesh = CreateMesh() };
            var face = item.Mesh.Polys[0];
            face.Texture.Texture = new WadTexture(image);
            face.Texture.BlendMode = BlendMode.Additive;
            item.Mesh.Polys[0] = face;
            wad.Statics.Add(item.Id, item);
            var instance = new StaticInstance { WadObjectId = item.Id, Position = center + Vector3.UnitZ * depth };
            room.AddObject(level, instance);
            return instance;
        }

        var green = ImageC.CreateNew(1, 1);
        green.SetPixel(0, 0, 0, 255, 0, 255);
        var first = AddStatic(1, nearFirst ? green : ImageC.Red, nearFirst ? -64 : 64);
        var second = AddStatic(2, nearFirst ? ImageC.Red : green, nearFirst ? 64 : -64);
        room.BuildGeometry();

        var camera = new ArcBallCamera(center, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 512.0f) *
            Matrix4x4.CreateTranslation(0, 0, 0.5f);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        uint Pixel(StaticInstance? selection, bool blend)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, colors, false, false, false, false, false, true, false, false,
                false, false, false, EditorMode.FaceEdit, 10, highlighted: selection is null ? null : HighlightedObjects.Create(selection),
                selectionTint: Vector4.One, hideTransparentFaces: blend);
            var pixels = surface.Draw(new Vector4(0, 0, 1, 1), commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF;
        }

        Assert.AreEqual(0xFFFFFFu, Pixel(null, true));
        Assert.AreEqual(0xFFFF00u, Pixel(nearFirst ? second : first, true));
        Assert.AreEqual(0x00FF00u, Pixel(nearFirst ? first : second, true));
        Assert.AreEqual(0x00FF00u, Pixel(null, false));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(255, true, 0xFF0000u)]
    [DataRow(2, true, 0x0000FFu)]
    [DataRow(3, true, 0x0300FCu)]
    [DataRow(0, false, 0xFF0000u)]
    public void OffscreenWadObjectsRespectVisibilityAndPickingWhenTheirEdgesEnterTheView(int alpha, bool hide, uint expectedPixel)
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var mesh = CreateMesh();
        var image = ImageC.CreateNew(1, 1);
        image.SetPixel(0, 0, 255, 0, 0, (byte)alpha);
        var face = mesh.Polys[0];
        face.Texture.Texture = new WadTexture(image);
        mesh.Polys[0] = face;

        for (int i = 0; i < mesh.VertexPositions.Count; i++)
            mesh.VertexPositions[i] += Vector3.UnitX * 2048.0f;

        var item = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        var actor = new WadMoveable(new WadMoveableId(1));
        actor.Bones.Add(new WadBone { Mesh = mesh });
        wad.Statics.Add(item.Id, item);
        wad.Moveables.Add(actor.Id, actor);

        var center = room.GetLocalCenter();
        var left = new StaticInstance { WadObjectId = item.Id, Position = center };
        var right = new MoveableInstance { WadObjectId = actor.Id, Position = center };
        room.AddObject(level, left);
        room.AddObject(level, right);
        room.BuildGeometry();

        var camera = new ArcBallCamera(center, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 512.0f) *
            Matrix4x4.CreateTranslation(0, 0, 0.5f);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
            default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false, true, true,
            false, false, false, false, false, EditorMode.FaceEdit, 10, hideTransparentFaces: hide);

        using var device = CreateDevice();
        var geometry = new WadSceneGeometry();
        using var renderer = new LevelRenderer(device, geometry);
        using var surface = new OffscreenSurface(device, 65, 65);

        void Check(uint expected)
        {
            var pixels = surface.Draw(Vector4.UnitZ, commands => renderer.RenderFrame(commands, scene, [room]));
            Assert.AreEqual(expected, BitConverter.ToUInt32(pixels, (32 * 65 + 16) * 4) & 0xFFFFFF);
            Assert.AreEqual(expected, BitConverter.ToUInt32(pixels, (32 * 65 + 48) * 4) & 0xFFFFFF);
        }

        Check(0x0000FFu);
        left.Position -= Vector3.UnitX * 2304.0f;
        right.Position -= Vector3.UnitX * 1792.0f;
        Check(expectedPixel);

        bool visible = expectedPixel != 0x0000FFu;
        var origin = center + room.WorldPos - Vector3.UnitZ;
        var leftRay = new Ray(origin - Vector3.UnitX * 256.0f, Vector3.UnitZ);
        var rightRay = new Ray(origin + Vector3.UnitX * 256.0f, Vector3.UnitZ);
        float nearest = float.PositiveInfinity;
        Assert.AreEqual(visible, geometry.Picker.TryPick(mesh, left.ObjectMatrix, leftRay, ref nearest, hide));
        nearest = float.PositiveInfinity;
        Assert.AreEqual(visible, geometry.TryPick(actor, level.Settings, right.ObjectMatrix, rightRay, ref nearest, hide));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void SelectingTheMiddleStaticPreservesBothInstanceRangesOfTheSameMesh()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var item = new WadStatic(new WadStaticId(1)) { Mesh = CreateMesh() };
        var face = item.Mesh.Polys[0];
        face.Texture.BlendMode = BlendMode.Additive;
        item.Mesh.Polys[0] = face;
        wad.Statics.Add(item.Id, item);

        var center = room.GetLocalCenter();
        var middle = new StaticInstance { WadObjectId = item.Id, Position = center };
        room.AddObject(level, new StaticInstance { WadObjectId = item.Id, Position = center - Vector3.UnitX * 340 });
        room.AddObject(level, middle);
        room.AddObject(level, new StaticInstance { WadObjectId = item.Id, Position = center + Vector3.UnitX * 340 });
        room.BuildGeometry();

        var camera = new ArcBallCamera(center, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 512.0f) *
            Matrix4x4.CreateTranslation(0, 0, 0.5f);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
            default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false, false, true,
            false, false, false, false, false, EditorMode.FaceEdit, 10, highlighted: HighlightedObjects.Create(middle),
            selectionTint: Vector4.One, hideTransparentFaces: true);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);
        var pixels = surface.Draw(Vector4.UnitZ, commands => renderer.RenderFrame(commands, scene, [room]));
        uint Pixel(int x) => BitConverter.ToUInt32(pixels, (32 * 65 + x) * 4) & 0xFFFFFF;

        Assert.AreEqual(0xFF00FFu, Pixel(10));
        Assert.AreEqual(0xFF0000u, Pixel(32));
        Assert.AreEqual(0xFF00FFu, Pixel(54));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void AdditiveRoomFaceBlendsOverObjectsBehindItButNotInFront()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var green = ImageC.CreateNew(4, 4);

        for (int y = 0; y < green.Height; y++)
        {
            for (int x = 0; x < green.Width; x++)
                green.SetPixel(x, y, 0, 255, 0, 255);
        }

        room.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, new TextureArea
        {
            Texture = new WadTexture(green),
            BlendMode = BlendMode.Additive,
            TexCoord1 = new Vector2(4, 0),
            TexCoord2 = new Vector2(4, 4),
            TexCoord3 = new Vector2(0, 4)
        });
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        var item = new WadStatic(new WadStaticId(1)) { Mesh = CreateMesh() };
        item.Mesh.VertexPositions = [new(-400, 0, -400), new(400, 0, -400), new(0, 0, 400)];
        wad.Statics.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = new Vector3(3.5f * Level.SectorSizeUnit, 0, 3.5f * Level.SectorSizeUnit);
        var instance = new StaticInstance { WadObjectId = item.Id, Position = center };
        room.AddObject(level, instance);
        room.BuildGeometry();

        var target = room.WorldPos + center;
        var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateLookAtLeftHanded(target + Vector3.UnitY * 512, target, Vector3.UnitZ) *
            Matrix4x4.CreateOrthographicLeftHanded(768, 768, 1, 1024);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
            default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
            false, true, false, false, false, false, false, EditorMode.FaceEdit, 10);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        uint Pixel(float height)
        {
            instance.Position = center + Vector3.UnitY * height;
            var pixels = surface.Draw(Vector4.UnitZ, commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF;
        }

        Assert.AreEqual(0xFF0000u, Pixel(128.0f));
        Assert.AreEqual(0xFFFF00u, Pixel(-128.0f));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void StaticFacesRespectLightingAndMaterialChanges()
    {
        var level = Level.CreateSimpleLevel();
        level.Settings.GameVersion = TRVersion.Game.TombEngine;
        var room = level.Rooms[0];
        room.Properties.AmbientLight = new Vector3(0.5f);
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        var item = new WadStatic(new WadStaticId(1)) { Mesh = CreateMesh() };
        wad.Statics.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = room.GetLocalCenter();
        var instance = new StaticInstance { WadObjectId = item.Id, Position = center, Color = new Vector3(0.5f) };
        room.AddObject(level, instance);
        room.BuildGeometry();

        var camera = new ArcBallCamera(center, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 512.0f) *
            Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
        var device = CreateDevice();

        using (device)
        {
            using var renderer = new LevelRenderer(device, new WadSceneGeometry());
            using var surface = new OffscreenSurface(device, 65, 65);

            var background = Vector4.Zero;
            HighlightedObjects? highlighted = null;
            byte[] pixels = [];

            uint Pixel(int x) => BitConverter.ToUInt32(pixels, (32 * 65 + x) * 4) & 0xFFFFFF;

            uint CenterPixel(bool showStatics, bool hideTransparentFaces, EditorMode mode = EditorMode.FaceEdit, bool realTint = false)
            {
                var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                    default, default, default, colors, false, false, false, false, false, showStatics, false, false,
                    false, false, false, mode, 10, highlighted: highlighted, hideTransparentFaces: hideTransparentFaces, showRealTintForObjects: realTint);
                pixels = surface.Draw(background, commands => renderer.RenderFrame(commands, scene, [room]));
                return Pixel(32);
            }

            Assert.AreEqual(0u, CenterPixel(false, true));
            Assert.AreEqual(0xFF0000u, CenterPixel(true, true));
            Assert.AreEqual(0xFF0000u, CenterPixel(true, false));

            // The origin and unscaled mesh are outside the view, but the scaled edge is visible.
            instance.Position = center + Vector3.UnitX * 1300.0f;
            instance.Scale = 5.0f;
            Assert.AreEqual(0u, CenterPixel(true, true));
            Assert.AreEqual(0xFF0000u, Pixel(60));

            instance.Position = center;
            instance.Scale = 1.0f;
            AssertRedIntensity(128, CenterPixel(true, true, EditorMode.Lighting));
            AssertRedIntensity(64, CenterPixel(true, true, EditorMode.Lighting, true));
            Assert.AreEqual(0xFF0000u, CenterPixel(true, true, EditorMode.FaceEdit, true));

            projection *= Matrix4x4.CreateScale(-1.0f, 1.0f, 1.0f);
            Assert.AreEqual(0xFF0000u, CenterPixel(true, true));

            var face = item.Mesh.Polys[0];
            face.Texture.BlendMode = BlendMode.Additive;
            item.Mesh.Polys[0] = face;
            renderer.InvalidateAllRooms();
            background = new Vector4(0.0f, 0.0f, 1.0f, 1.0f);
            Assert.AreEqual(0xFF00FFu, CenterPixel(true, true));
            Assert.AreEqual(0xFF0000u, CenterPixel(true, false));

            var other = new StaticInstance { WadObjectId = item.Id, Position = center + Vector3.UnitX * 384.0f };
            room.AddObject(level, other);
            room.AddObject(level, new StaticInstance { WadObjectId = item.Id, Position = center - Vector3.UnitX * 384.0f });
            highlighted = HighlightedObjects.Create(instance);
            Assert.AreEqual(0xFF0000u, CenterPixel(true, true));
            Assert.AreEqual(0xFF00FFu, Pixel(8));
            highlighted = HighlightedObjects.Create(other);
            Assert.AreEqual(0xFF00FFu, CenterPixel(true, true));
            Assert.AreEqual(0xFF0000u, Pixel(8));
            Assert.AreEqual(0xFF00FFu, Pixel(56));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WadVertexLightingUsesClassicLuminanceWithoutChangingTombEngineColors(bool moveable)
    {
        var (level, camera, projection) = CreateRedFloor();
        var room = level.Rooms[0];
        var mesh = CreateMesh();
        mesh.VertexPositions = [new(-400, 0, -400), new(400, 0, -400), new(400, 0, 400), new(-400, 0, 400)];
        mesh.VertexColors = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitX, Vector3.UnitY];
        var quad = mesh.Polys[0];
        quad.Shape = WadPolygonShape.Quad;
        quad.Index3 = 3;
        quad.Texture.TexCoord2 = Vector2.One;
        quad.Texture.TexCoord3 = Vector2.UnitY;
        mesh.Polys[0] = quad;
        mesh.LightingType = WadMeshLightingType.VertexColors;
        var item = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        wad.Statics.Add(item.Id, item);
        var actor = new WadMoveable(new WadMoveableId(1));
        actor.Bones.Add(new WadBone { Mesh = mesh });
        wad.Moveables.Add(actor.Id, actor);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var position = camera.Target - room.WorldPos + Vector3.UnitY * 128.0f;
        room.AddObject(level, new StaticInstance { WadObjectId = item.Id, Position = position });
        room.AddObject(level, new MoveableInstance { WadObjectId = actor.Id, Position = position });
        var colors = new SectorColoringInfo(new ColorScheme());
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        uint Sample(TRVersion.Game version)
        {
            level.Settings.GameVersion = version;
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, colors, false, false, false, true, moveable, !moveable, false, false,
                false, false, false, EditorMode.Lighting, 10.0f, showRealTintForObjects: true);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF;
        }

        Assert.AreEqual(0u, Sample(TRVersion.Game.TombEngine));
        AssertRedIntensity(182, Sample(TRVersion.Game.TR4));
        AssertRedIntensity(182, Sample(TRVersion.Game.TRNG));
        Assert.AreEqual(0u, Sample(TRVersion.Game.TombEngine));

        mesh.VertexColors[1] = mesh.VertexColors[3] = Vector3.UnitY * 2.0f;
        renderer.InvalidateAllRooms();
        Assert.AreEqual(0x005E00u, Sample(TRVersion.Game.TombEngine));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void PosedSkinReplacesHiddenBoneGeometry()
    {
        var level = Level.CreateSimpleLevel();
        level.Settings.GameVersion = TRVersion.Game.TombEngine;
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        room.Properties.AmbientLight = new Vector3(0.5f);
        var skin = CreateMesh();
        skin.LightingType = WadMeshLightingType.VertexColors;
        skin.VertexColors = [Vector3.One, Vector3.One, Vector3.One];
        var hidden = CreateMesh();
        hidden.Hidden = true;
        var hiddenFace = hidden.Polys[0];
        var white = ImageC.CreateNew(1, 1);
        white.SetPixel(0, 0, 255, 255, 255);
        hiddenFace.Texture.Texture = new WadTexture(white);
        hidden.Polys[0] = hiddenFace;
        var item = new WadMoveable(new WadMoveableId(1)) { Skin = skin };
        item.Bones.Add(new WadBone { Mesh = hidden });
        var animation = new WadAnimation();
        animation.KeyFrames.Add(new WadKeyFrame { Offset = new Vector3(256, 0, 0) });
        item.Animations.Add(animation);

        for (int i = 0; i < hidden.VertexPositions.Count; i++)
            hidden.VertexPositions[i] -= Vector3.UnitX * 512.0f;

        wad.Moveables.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = room.GetLocalCenter();
        room.AddObject(level, new MoveableInstance { WadObjectId = item.Id, Position = center });
        room.BuildGeometry();

        var camera = new ArcBallCamera(center, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 512.0f) *
            Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
            default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
            true, false, false, false, false, false, false, EditorMode.FaceEdit, 10);
        var device = CreateDevice();

        using (device)
        {
            using var renderer = new LevelRenderer(device, new WadSceneGeometry());
            using var surface = new OffscreenSurface(device, 65, 65);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            Assert.AreEqual(0xFF0000u, BitConverter.ToUInt32(pixels, (32 * 65 + 48) * 4) & 0xFFFFFF);
            Assert.AreEqual(0u, BitConverter.ToUInt32(pixels, (32 * 65 + 16) * 4) & 0xFFFFFF);

            var lighting = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
                true, false, false, false, false, false, false, EditorMode.Lighting, 10, showRealTintForObjects: true);
            pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, lighting, [room]));
            AssertRedIntensity(128, BitConverter.ToUInt32(pixels, (32 * 65 + 48) * 4) & 0xFFFFFF);

            animation.KeyFrames[0].Offset = new Vector3(-256, 0, 0);
            renderer.InvalidateAllRooms();
            pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            Assert.AreEqual(0u, BitConverter.ToUInt32(pixels, (32 * 65 + 48) * 4) & 0xFFFFFF);
            Assert.AreEqual(0xFF0000u, BitConverter.ToUInt32(pixels, (32 * 65 + 16) * 4) & 0xFFFFFF);
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ObjectQualityRebuildsCachedMeshUvsWithoutChangingTheSourceImage(bool safeMode)
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        var image = ImageC.CreateNew(512, 8);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
                image.SetPixel(x, y, (byte)(20 + 60 * (x % 4)), 0, 0);
        }

        var mesh = CreateMesh();
        var face = mesh.Polys[0];
        face.Texture.Texture = new WadTexture(image);
        face.Texture.TexCoord1 = new Vector2(512, 0);
        face.Texture.TexCoord2 = new Vector2(0, 8);
        mesh.Polys[0] = face;
        var item = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        wad.Statics.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = room.GetLocalCenter();
        room.AddObject(level, new StaticInstance { WadObjectId = item.Id, Position = center });
        room.BuildGeometry();

        var camera = new ArcBallCamera(center, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 512.0f) *
            Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
        var device = CreateDevice();

        using (device)
        {
            using var renderer = new LevelRenderer(device, new WadSceneGeometry(), safeMode);
            using var surface = new OffscreenSurface(device, 257, 65, antialias: false);

            byte[] Sample(ObjectTextureQuality quality)
            {
                var scene = new RenderScene(level, camera, new System.Drawing.Size(257, 65), projection, room,
                    default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
                    false, true, false, false, false, false, false, EditorMode.FaceEdit, 10,
                    bilinearFilter: false, objectQuality: quality);
                var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
                return Enumerable.Range(90, 76).Select(x => pixels[(32 * 257 + x) * 4 + 2]).ToArray();
            }

            var high = Sample(ObjectTextureQuality.High);
            Assert.AreEqual(4, high.Distinct().Count());
            Assert.AreEqual(2, Sample(ObjectTextureQuality.Medium).Distinct().Count());
            var low = Sample(ObjectTextureQuality.Low);
            Assert.IsTrue(low.All(value => Math.Abs(value - 110) <= 1));
            CollectionAssert.AreEqual(high, Sample(ObjectTextureQuality.High));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BrushAndFlybyOverlaysFollowRoomAndObjectSurfaces(bool showObject)
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var center = new Vector3(3.5f * Level.SectorSizeUnit, 0, 3.5f * Level.SectorSizeUnit);
        room.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, new TextureArea
        {
            Texture = new WadTexture(ImageC.Red),
            TexCoord1 = Vector2.UnitX,
            TexCoord2 = Vector2.One,
            TexCoord3 = Vector2.UnitY
        });

        var mesh = CreateMesh();
        mesh.VertexPositions = [new(-400, 0, -400), new(400, 0, -400), new(0, 0, 400)];
        var item = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        wad.Statics.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        room.AddObject(level, new StaticInstance { WadObjectId = item.Id, Position = center + Vector3.UnitY * 128.0f });
        room.BuildGeometry();

        var target = room.WorldPos + center;
        var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateLookAtLeftHanded(target + Vector3.UnitY * 512, target, Vector3.UnitZ) *
            Matrix4x4.CreateOrthographicLeftHanded(768, 768, 1, 1024);
        var colors = new SectorColoringInfo(new ColorScheme());
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        uint Sample(int shape = 0, float x = 0, float z = 0, float rotation = -1, int focus = 0)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, colors, false, false, false, true, false, showObject, false, false,
                false, false, false, EditorMode.ObjectPlacement, 1.0f / 2048.0f,
                brush: shape == 0 ? null : (shape, new Vector4(target + new Vector3(x, 0, z), 256), new Vector4(Vector3.One, 0.25f), rotation),
                dof: focus == 0 ? null : (new Vector4(target, 128), new Vector4(Vector3.UnitY, 64), new Vector4(0, 0, 0, focus)));
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF;
        }

        Assert.AreEqual(0xFF0000u, Sample(1, 210, 210));
        Assert.AreEqual(0xBF4040u, Sample(2, 210, 210));
        Assert.AreEqual(0xFFFFFFu, Sample(1, 256, 0));
        Assert.AreEqual(0xFFFFFFu, Sample(1, 0, -128, 0));
        Assert.AreEqual(0xBF4040u, Sample(1, 0, -128, 90));
        AssertRedIntensity(128, Sample(focus: 1));
        AssertRedIntensity(showObject ? 255 : 128, Sample(focus: 2));
        AssertRedIntensity(showObject ? 128 : 255, Sample(focus: 3));
        Assert.AreEqual(0xFF0000u, Sample());

        if (!showObject)
        {
            room.Properties.Hidden = true;
            Assert.AreEqual(0x660000u, Sample());
            Assert.AreEqual(0xFFFFFFu, Sample(1, 256, 0, focus: 1));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(EditorMode.Geometry)]
    [DataRow(EditorMode.FaceEdit)]
    [DataRow(EditorMode.Lighting)]
    [DataRow(EditorMode.ObjectPlacement)]
    public void ABrushAndHighlightedSectors_AreShownInEveryMode(EditorMode mode)
    {
        var (level, camera, projection) = CreateRedFloor();
        Room room = level.Rooms[0];
        Vector3 middle = room.WorldPos + new Vector3(3.5f * Level.SectorSizeUnit, 0, 3.5f * Level.SectorSizeUnit);
        var colors = new SectorColoringInfo(new ColorScheme { ColorFloor = new Vector4(0.2f, 0.4f, 0.6f, 1) });
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        uint plain = Sample(default, null);

        Assert.AreNotEqual(plain, Sample(default, 400.0f));
        Assert.AreNotEqual(plain, Sample(new RectangleInt2(3, 3, 3, 3), null));
        Assert.AreEqual(plain, Sample(new RectangleInt2(1, 1, 2, 2), 10.0f));
        AssertNoValidationErrors(device);

        uint Sample(RectangleInt2 highlight, float? radius)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, highlight, default, colors, false, false, false, false, false, false, false,
                false, false, false, false, mode, 1.0f / 1024.0f,
                brush: radius is { } size ? (1, new Vector4(middle, size), new Vector4(Vector3.One, 0.25f), -1) : null);
            byte[] pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (32 * 65 + 14) * 4) & 0xFFFFFF;
        }
    }

    private static (Level Level, ArcBallCamera Camera, Matrix4x4 Projection) CreateRedFloor()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        room.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, new TextureArea
        {
            Texture = new WadTexture(ImageC.Red),
            TexCoord1 = Vector2.UnitX,
            TexCoord2 = Vector2.One,
            TexCoord3 = Vector2.UnitY
        });
        room.BuildGeometry();

        var target = room.WorldPos + new Vector3(3.5f * Level.SectorSizeUnit, 0, 3.5f * Level.SectorSizeUnit);
        var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateLookAtLeftHanded(target + Vector3.UnitY * 512, target, Vector3.UnitZ) *
            Matrix4x4.CreateOrthographicLeftHanded(1024, 1024, 1, 1024);

        return (level, camera, projection);
    }

    [TestMethod]
    [DataRow(BlendMode.Subtract, 128, 0, 51)]
    [DataRow(BlendMode.Exclude, 0, 255, 255)]
    [DataRow(BlendMode.Screen, 179, 0, 51)]
    [DataRow(BlendMode.Lighten, 204, 0, 128)]
    public void ExtraBlendingToggleUpdatesCachedRoomCheckerboard(BlendMode mode, int red, int green, int blue)
    {
        var (level, camera, projection) = CreateRedFloor();
        var room = level.Rooms[0];
        var tile = room.Sectors[3, 3].GetFaceTexture(SectorFace.Floor);
        tile.BlendMode = mode;
        room.Drawn.SetTexture(new FaceId(3, 3, SectorFace.Floor), tile);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 128, 128);

        byte[] Draw(bool extra)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(128, 128), projection, room,
                default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
                false, false, false, false, false, false, false, EditorMode.FaceEdit, 10, showExtraBlendingModes: extra);
            return surface.Draw(Vector4.UnitZ, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        var additive = Draw(false);
        var checker = Draw(true);

        // Adjacent cell centers avoid the antialiased checker edges.
        int first = (8 * 128 + 8) * 4;
        int second = (8 * 128 + 24) * 4;
        Assert.AreEqual(0xFF00FFu, BitConverter.ToUInt32(additive, first) & 0xFFFFFF);
        Assert.AreEqual(0xFF00FFu, BitConverter.ToUInt32(additive, second) & 0xFFFFFF);

        if (checker[first + 2] > checker[second + 2])
            (first, second) = (second, first);

        Assert.AreEqual(red, (int)checker[first + 2], 1);
        Assert.AreEqual(green, (int)checker[first + 1], 1);
        Assert.AreEqual(blue, (int)checker[first], 1);
        Assert.AreEqual(255, checker[second + 2]);
        Assert.AreEqual(0, checker[second + 1]);
        Assert.AreEqual(mode == BlendMode.Exclude ? 128 : 255, (int)checker[second], 1);
        CollectionAssert.AreEqual(additive, Draw(false));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void RoomTextureWarningsFollowParentBoundsAndGameChanges()
    {
        var (level, camera, projection) = CreateRedFloor();
        var room = level.Rooms[0];
        var image = ImageC.CreateNew(512, 16);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
                image.SetPixel(x, y, 255, 0, 0);
        }

        var tile = new TextureArea
        {
            Texture = new WadTexture(image),
            TexCoord1 = new Vector2(320, 0),
            TexCoord2 = new Vector2(320, 16),
            TexCoord3 = new Vector2(0, 16)
        };
        room.Drawn.SetTexture(new FaceId(3, 3, SectorFace.Floor), tile);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        byte[] Draw(TRVersion.Game game)
        {
            level.Settings.GameVersion = game;
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
                false, false, false, false, false, false, false, EditorMode.FaceEdit, 10);
            return surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        var warning = Draw(TRVersion.Game.TR4);
        var valid = Draw(TRVersion.Game.TombEngine);
        Assert.AreEqual(0xFF0000u, BitConverter.ToUInt32(valid, (32 * 65 + 32) * 4) & 0xFFFFFF);
        Assert.IsTrue(MemoryMarshal.Cast<byte, uint>(warning).ContainsAnyExcept(BitConverter.ToUInt32(warning)));
        CollectionAssert.AreNotEqual(valid, warning);
        CollectionAssert.AreEqual(warning, Draw(TRVersion.Game.TR4));

        tile.ParentArea = new Rectangle2(400, 0, 512, 16);
        room.Drawn.SetTexture(new FaceId(3, 3, SectorFace.Floor), tile);
        renderer.InvalidateRoomTextures(room);
        CollectionAssert.AreEqual(warning, Draw(TRVersion.Game.TombEngine));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void OnlyDoubleSidedRoomFacesAreVisibleFromBelowAfterPainting_AndNeverInTheGeometryView()
    {
        var (level, camera, _) = CreateRedFloor();
        var room = level.Rooms[0];
        var target = room.WorldPos + new Vector3(3.5f * Level.SectorSizeUnit, 0, 3.5f * Level.SectorSizeUnit);
        var projection = Matrix4x4.CreateLookAtLeftHanded(target - Vector3.UnitY * 512, target, Vector3.UnitZ) *
            Matrix4x4.CreateOrthographicLeftHanded(768, 768, 1, 1024);
        var colors = new SectorColoringInfo(new ColorScheme { ColorSelection = new Vector4(0, 1, 0, 1) });
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        uint Sample(EditorMode mode)
        {
            var selection = mode == EditorMode.Geometry ? new RectangleInt2(3, 3, 3, 3) : default;
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                selection, default, default, colors, false, false, false, false, false, false,
                false, false, false, false, false, mode, 1.0f / 1024.0f);
            var pixels = surface.Draw(Vector4.UnitZ, commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (32 * 65 + 12) * 4) & 0xFFFFFF;
        }

        var tile = room.Sectors[3, 3].GetFaceTexture(SectorFace.Floor);

        void Paint(bool doubleSided, BlendMode blend)
        {
            tile.DoubleSided = doubleSided;
            tile.BlendMode = blend;
            room.Drawn.SetTexture(new FaceId(3, 3, SectorFace.Floor), tile);
            renderer.InvalidateRoomTextures(room);
        }

        Assert.AreEqual(0x0000FFu, Sample(EditorMode.Geometry));
        Assert.AreEqual(0x0000FFu, Sample(EditorMode.FaceEdit));
        Paint(true, BlendMode.Normal);
        Assert.AreEqual(0xFF0000u, Sample(EditorMode.FaceEdit));
        Assert.AreEqual(0x0000FFu, Sample(EditorMode.Geometry));

        Paint(true, BlendMode.Additive);
        Assert.AreEqual(0xFF00FFu, Sample(EditorMode.FaceEdit));
        Assert.AreEqual(0x0000FFu, Sample(EditorMode.Geometry));
        Paint(false, BlendMode.Additive);
        Assert.AreEqual(0x0000FFu, Sample(EditorMode.FaceEdit));
        Assert.AreEqual(0x0000FFu, Sample(EditorMode.Geometry));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void GeometryAndSectorTilesSharePriorityTransitionColors()
    {
        var (level, camera, projection) = CreateRedFloor();
        var room = level.Rooms[0];
        room.Sectors[3, 3].Flags = SectorFlags.NotWalkableFloor | SectorFlags.Box;
        var scheme = new ColorScheme { ColorNotWalkable = new Vector4(1, 0, 0, 1), ColorBox = new Vector4(0, 0, 1, 1) };
        var colors = new SectorColoringInfo(scheme);
        colors.SetPriority(SectorColoringType.Box, fast: false);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        void Check(float progress, Vector4 expected, uint rgb)
        {
            colors.TransitionValue = progress;
            var tiles = colors.GetColors(scheme, room, 3, 3, false);
            Assert.IsNotNull(tiles);
            Assert.AreEqual(expected, tiles.Single(tile => tile.Shape == SectorColoringShape.Rectangle).Color);

            renderer.InvalidateSectorColors();
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false,
                false, false, false, false, EditorMode.Geometry, 1.5f / 1024.0f);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            Assert.AreEqual(rgb, BitConverter.ToUInt32(pixels, (32 * 65 + 12) * 4) & 0xFFFFFF);
        }

        Check(0.0f, scheme.ColorNotWalkable, 0xFF0000u);
        Check(0.25f, new Vector4(0.75f, 0, 0.25f, 1), 0xBF0040u);
        Check(1.0f, scheme.ColorBox, 0x0000FFu);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void AMarkedSector_HasTheColorOfTheMarkOnItsFloorAndInTheGrid()
    {
        var (level, camera, projection) = CreateRedFloor();
        Room room = level.Rooms[0];
        room.Sectors[3, 3].Flags = SectorFlags.Box;
        var scheme = new ColorScheme { ColorBox = new Vector4(0, 0, 1, 1) };
        var colors = new SectorColoringInfo(scheme);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        Check(scheme.ColorBox, 0x0000FFu);
        colors.FindMark = (markedRoom, x, z) => markedRoom == room && (x, z) == (3, 3) ? new Vector4(0, 1, 0, 1) : null;
        Check(new Vector4(0, 1, 0, 1), 0x00FF00u);
        colors.FindMark = null;
        Check(scheme.ColorBox, 0x0000FFu);
        AssertNoValidationErrors(device);

        void Check(Vector4 expected, uint rgb)
        {
            Assert.AreEqual(expected, colors.GetColors(scheme, room, 3, 3, false)!.Single(static tile => tile.Shape == SectorColoringShape.Rectangle).Color);

            renderer.InvalidateSectorColors();
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false,
                false, false, false, false, EditorMode.Geometry, 1.5f / 1024.0f);
            byte[] pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            Assert.AreEqual(rgb, BitConverter.ToUInt32(pixels, (32 * 65 + 12) * 4) & 0xFFFFFF);
        }
    }

    [TestMethod]
    public void GeometrySelectionChangesArrowsAndRoomsWithoutRebuildingTheFloor()
    {
        var (level, camera, projection) = CreateRedFloor();
        var room = level.Rooms[0];
        var other = new Room(level, 4, 4, Vector3.One);
        var colors = new SectorColoringInfo(new ColorScheme { ColorSelection = new Vector4(0, 0.8f, 0, 1) });
        var sector = new RectangleInt2(3, 3, 3, 3);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        byte[] Draw(Room active, ArrowType arrow, RectangleInt2 area)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, active,
                area, default, arrow, colors, false, false, false, false, false, false, false,
                false, false, false, false, EditorMode.Geometry, 1.5f / 1024.0f);
            return surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        var floor = Draw(room, ArrowType.EntireFace, default);
        var selections = new List<byte[]>();

        foreach (var arrow in Enum.GetValues<ArrowType>())
        {
            var selected = Draw(room, arrow, sector);
            Assert.IsFalse(floor.AsSpan().SequenceEqual(selected), arrow.ToString());
            Assert.IsFalse(selections.Any(previous => previous.AsSpan().SequenceEqual(selected)), arrow.ToString());
            selections.Add(selected);
            CollectionAssert.AreEqual(floor, Draw(other, arrow, sector));
        }

        CollectionAssert.AreEqual(floor, Draw(room, ArrowType.EdgeN, default));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheSoftEdgeOfAGrateShowsTheRoomBehindItAndNotTheBackground(bool grateFirst)
    {
        var (level, camera, projection) = CreateRedFloor();
        var below = level.Rooms[0];
        var above = new Room(level, below.NumXSectors, below.NumZSectors, Vector3.One, "Grate")
        {
            Position = below.Position + new VectorInt3(0, 256, 0)
        };
        level.AssignRoomToFree(above);

        // One see-through column between solid green ones.
        var grate = ImageC.CreateNew(8, 8);

        for (int y = 0; y < grate.Height; y++)
        {
            for (int x = 0; x < grate.Width; x++)
                grate.SetPixel(x, y, 0, 255, 0, x == 4 ? (byte)0 : (byte)255);
        }

        above.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, new TextureArea
        {
            Texture = new WadTexture(grate),
            TexCoord1 = new Vector2(8, 0),
            TexCoord2 = new Vector2(8, 8),
            TexCoord3 = new Vector2(0, 8)
        });
        above.BuildGeometry();

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 128, 128);

        byte[] Draw(bool bilinear)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(128, 128), projection, below,
                default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
                false, false, false, false, false, false, false, EditorMode.FaceEdit, 10, bilinearFilter: bilinear);
            Room[] rooms = grateFirst ? [above, below] : [below, above];
            return surface.Draw(Vector4.UnitZ, commands => renderer.RenderFrame(commands, scene, rooms));
        }

        foreach (bool bilinear in new[] { false, true })
        {
            var pixels = Draw(bilinear).Chunk(4).Select(pixel => (Red: pixel[2], Green: pixel[1], Blue: pixel[0])).ToArray();

            Assert.IsTrue(pixels.All(pixel => pixel.Blue == 0), "The background shows through.");
            Assert.IsTrue(pixels.Any(pixel => pixel is { Red: 0, Green: 255 }), "The grate is missing.");
            Assert.IsTrue(pixels.Any(pixel => pixel is { Red: > 200, Green: < 55 }), "The room below is missing.");
            Assert.AreEqual(bilinear, pixels.Any(pixel => pixel is { Red: > 50, Green: > 50 }), "Only the filter mixes the two.");
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void SectorArrowsStaySmoothWithoutViewportFiltering()
    {
        var (level, camera, projection) = CreateRedFloor();
        var room = level.Rooms[0];
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 128, 128);

        byte[] Draw(ArrowType arrow, bool bilinear)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(128, 128), projection, room,
                new RectangleInt2(3, 3, 3, 3), default, arrow, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
                false, false, false, false, false, false, false, EditorMode.Geometry, 1.5f / 1024.0f, bilinearFilter: bilinear);
            return surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        var smooth = Draw(ArrowType.EdgeN, true);
        CollectionAssert.AreNotEqual(Draw(ArrowType.EntireFace, true), smooth);
        CollectionAssert.AreEqual(smooth, Draw(ArrowType.EdgeN, false));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(64, 48, 1.0f, 2, 2, 14)]
    [DataRow(65, 49, 1.0f, 1, 1, 13)]
    [DataRow(64, 49, 1.0f, 2, 1, 14)]
    [DataRow(128, 96, 2.0f, 2, 2, 26)]
    [DataRow(129, 97, 1.25f, 1, 1, 17)]
    public void TheCrosshairMarksTheExactMiddleOverTheScene(int width, int height, float scale, int columns, int rows, int length)
    {
        var (level, camera, projection) = CreateRedFloor();
        var room = level.Rooms[0];
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, width, height);

        byte[] Draw(float crosshairScale)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(width, height), projection, room,
                default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
                false, false, false, false, false, false, false, EditorMode.FaceEdit, 1.5f / 1024.0f, crosshairScale: crosshairScale);
            return surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        byte[] plain = Draw(0.0f);
        byte[] marked = Draw(scale);
        var white = new List<(int X, int Y)>();
        var changed = new List<(int X, int Y)>();

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                uint before = BitConverter.ToUInt32(plain, (y * width + x) * 4) & 0xFFFFFF;
                uint after = BitConverter.ToUInt32(marked, (y * width + x) * 4) & 0xFFFFFF;

                if (after != before)
                    changed.Add((x, y));

                if (after != before && after == 0xFFFFFF)
                    white.Add((x, y));
            }
        }

        // The same number of pixels on both sides of the middle, in both directions.
        Assert.AreEqual(width - 1, white.Min(pixel => pixel.X) + white.Max(pixel => pixel.X));
        Assert.AreEqual(height - 1, white.Min(pixel => pixel.Y) + white.Max(pixel => pixel.Y));
        Assert.AreEqual(columns, white.Where(pixel => pixel.Y == white.Min(other => other.Y)).Count());
        Assert.AreEqual(rows, white.Where(pixel => pixel.X == white.Min(other => other.X)).Count());
        Assert.AreEqual((width - length) / 2, white.Min(pixel => pixel.X));

        // The dark edge goes around the white cross, and the rest of the picture stays as it was.
        Assert.AreEqual(width - 1, changed.Min(pixel => pixel.X) + changed.Max(pixel => pixel.X));
        Assert.IsTrue(changed.Min(pixel => pixel.X) < white.Min(pixel => pixel.X));
        Assert.IsTrue(changed.Min(pixel => pixel.Y) < white.Min(pixel => pixel.Y));
        Assert.IsTrue(changed.Count < 20 * 20 * scale * scale);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void TexturedSelectionUsesSchemeOutlineAndHighlightBrightensTheFace()
    {
        var (level, camera, projection) = CreateRedFloor();
        var room = level.Rooms[0];
        var colors = new SectorColoringInfo(new ColorScheme { ColorSelection = new Vector4(0, 0.8f, 0, 1) });
        var sector = new RectangleInt2(3, 3, 3, 3);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        var otherRoom = new Room(level, 4, 4, Vector3.One);

        uint Sample(bool selected, bool highlighted, int x, bool fade = false, bool active = true)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, active ? room : otherRoom,
                selected ? sector : default, highlighted ? sector : default, default, colors, false, false,
                false, fade, false, false, false, false, false, false, false, EditorMode.FaceEdit, 1.5f / 1024.0f);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (32 * 65 + x) * 4) & 0xFFFFFF;
        }

        Assert.AreEqual(0x00CC00u, Sample(true, false, 0));
        Assert.AreEqual(0xFF1400u, Sample(true, false, 12));
        Assert.AreEqual(0xFF3333u, Sample(false, true, 12));
        Assert.AreEqual(0xFF0000u, Sample(true, true, 12, active: false));
        Assert.AreEqual(0xFF0000u, Sample(false, false, 32));

        room.Properties.Hidden = true;
        Assert.AreEqual(0x005200u, Sample(true, false, 0, fade: true));
        Assert.AreEqual(0x00CC00u, Sample(true, false, 0));
        Assert.AreEqual(0x660800u, Sample(true, false, 12, fade: true));

        colors.SectorColorScheme.ColorSelection = new Vector4(0, 0, 1, 1);
        renderer.InvalidateSectorColors();
        Assert.AreEqual(0x0000FFu, Sample(true, false, 0));

        room.Properties.Hidden = false;
        var additive = room.Sectors[3, 3].GetFaceTexture(SectorFace.Floor);
        additive.BlendMode = BlendMode.Additive;
        room.Drawn.SetTexture(new FaceId(3, 3, SectorFace.Floor), additive);
        renderer.InvalidateRoomMesh(room);

        Assert.AreEqual(0xFF3333u, Sample(false, true, 12));
        Assert.AreEqual(0xFF0000u, Sample(false, true, 12, active: false));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void LightingTracksGamePrecisionAndOverbrightColorsOnCachedRoomMeshes()
    {
        var (level, camera, projection) = CreateRedFloor();
        var room = level.Rooms[0];

        for (int i = 0; i < room.Drawn.Colors.Count; i++)
            room.Drawn.ColorSpan[i] = new Vector3(0.58f, 0.0f, 1.5f);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        uint Sample(TRVersion.Game game, bool white = false)
        {
            level.Settings.GameVersion = game;
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
                false, false, false, false, false, white, false, EditorMode.Lighting, 10);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF;
        }

        Assert.AreEqual(0x940000u, Sample(TRVersion.Game.TombEngine));
        Assert.AreEqual(0x9400FFu, Sample(TRVersion.Game.TombEngine, white: true));
        Assert.AreEqual(0x940000u, Sample(TRVersion.Game.TombEngine));
        Assert.AreEqual(0x3B0000u, Sample(TRVersion.Game.TR2));
        Assert.AreEqual(0x3B3B3Bu, Sample(TRVersion.Game.TR1, white: true));
        Assert.AreEqual(0x8F0020u, Sample(TRVersion.Game.TR4));
        level.Settings.Room32BitLighting = false;
        Assert.AreEqual(0x8F0020u, Sample(TRVersion.Game.TRNG));
        level.Settings.Room32BitLighting = true;
        Assert.AreEqual(0x940020u, Sample(TRVersion.Game.TRNG));

        for (int i = 0; i < room.Drawn.Colors.Count; i++)
            room.Drawn.ColorSpan[i] = Vector3.UnitY;

        renderer.InvalidateRoomLighting(room);
        Assert.AreEqual(0x00FF00u, Sample(TRVersion.Game.TRNG, white: true));
        Assert.AreEqual(0u, Sample(TRVersion.Game.TRNG));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(BlendMode.Normal, 255, 0xFF0000u)]
    [DataRow(BlendMode.Normal, 0, 0x0000FFu)]
    [DataRow(BlendMode.AlphaTest, 64, 0x4000BFu)]
    [DataRow(BlendMode.Additive, 255, 0xFF00FFu)]
    public void PaintingAnUnusedRegionPreservesPreviousUvsAndAlpha(BlendMode mode, int alpha, uint expected)
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var image = ImageC.CreateNew(128, 64);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
                image.SetPixel(x, y, (byte)(x < 64 ? 255 : 0), (byte)(x < 64 ? 0 : 255), 0, (byte)(x < 64 ? alpha : 255));
        }

        var texture = new WadTexture(image);
        TextureArea Tile(float u) => new()
        {
            BlendMode = mode,
            Texture = texture,
            TexCoord0 = new Vector2(u, 0),
            TexCoord1 = new Vector2(u + 64, 0),
            TexCoord2 = new Vector2(u + 64, 64),
            TexCoord3 = new Vector2(u, 64)
        };

        var neighbor = Tile(0);
        neighbor.BlendMode = mode == BlendMode.Additive ? BlendMode.Normal : BlendMode.Additive;
        room.Sectors[2, 3].SetFaceTexture(SectorFace.Floor, neighbor);
        room.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, Tile(0));
        room.Sectors[4, 3].SetFaceTexture(SectorFace.Floor, neighbor);
        room.BuildGeometry();
        var target = room.WorldPos + new Vector3(3.5f * Level.SectorSizeUnit, 0, 3.5f * Level.SectorSizeUnit);
        var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateLookAtLeftHanded(target + Vector3.UnitY * 512, target, Vector3.UnitZ) *
            Matrix4x4.CreateOrthographicLeftHanded(768, 768, 1, 1024);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
            default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
            false, false, false, false, false, false, false, EditorMode.FaceEdit, 10);
        var device = CreateDevice();

        using (device)
        {
            using var renderer = new LevelRenderer(device, new WadSceneGeometry());
            using var surface = new OffscreenSurface(device, 65, 65);

            uint Sample()
            {
                var pixels = surface.Draw(Vector4.UnitZ, commands => renderer.RenderFrame(commands, scene, [room]));
                return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF;
            }

            Assert.AreEqual(expected, Sample());
            room.Drawn.SetTexture(new FaceId(3, 3, SectorFace.Floor), Tile(64));
            renderer.InvalidateRoom(room);
            Assert.AreEqual(mode == BlendMode.Additive ? 0x00FFFFu : 0x00FF00u, Sample());
            room.Drawn.SetTexture(new FaceId(3, 3, SectorFace.Floor), Tile(0));
            renderer.InvalidateRoom(room);
            Assert.AreEqual(expected, Sample());
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void OverlappingGameSpritesBlendBackToFrontAndKeepObjectOrderAtEqualDepth()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TR2);
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        var translucent = ImageC.CreateNew(1, 1);
        translucent.SetPixel(0, 0, 0, 255, 0, 128);
        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));
        var alignment = new RectangleInt2(-128, -128, 128, 128);
        sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(translucent), Alignment = alignment });
        sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(ImageC.Red), Alignment = alignment });
        wad.SpriteSequences.Add(sequence.Id, sequence);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = room.GetLocalCenter();
        var first = new SpriteInstance { Sequence = 1, Frame = 0, Position = center };
        room.AddObject(level, first);
        room.AddObject(level, new SpriteInstance { Sequence = 1, Frame = 1, Position = center });

        // Force a sort even when the first two sprites are at the same depth.
        room.AddObject(level, new SpriteInstance { Sequence = 1, Frame = 0, Position = center + Vector3.UnitZ * 256.0f });
        room.BuildGeometry();

        var camera = new ArcBallCamera(center + room.WorldPos, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 700.0f) *
            Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
            default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
            false, false, false, true, false, false, false, EditorMode.FaceEdit, 10);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        uint Sample(float offset)
        {
            first.Position = center + Vector3.UnitZ * offset;
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF;
        }

        Assert.AreEqual(0x7F8000u, Sample(-128));
        Assert.AreEqual(0xFF0000u, Sample(128));
        Assert.AreEqual(0xFF0000u, Sample(0));
        Assert.AreEqual(0x7F8000u, Sample(-128));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void GameSpritesRespectViewportFilteringWithoutChangingTheirBounds()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TR2);
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        var image = ImageC.CreateNew(4, 1);
        image.SetPixel(0, 0, 255, 0, 0);
        image.SetPixel(1, 0, 0, 255, 0);
        image.SetPixel(2, 0, 0, 255, 0);
        image.SetPixel(3, 0, 255, 0, 0);
        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));
        sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(image), Alignment = new RectangleInt2(-400, -100, 400, 100) });
        wad.SpriteSequences.Add(sequence.Id, sequence);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = room.GetLocalCenter();
        room.AddObject(level, new SpriteInstance { Sequence = 1, Frame = 0, Position = center });
        room.BuildGeometry();

        var camera = new ArcBallCamera(center + room.WorldPos, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 700.0f) *
            Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        byte[] Draw(bool bilinear)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
                false, false, false, true, false, false, false, EditorMode.FaceEdit, 10, bilinearFilter: bilinear);
            return surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        static uint Pixel(byte[] pixels, int x) => BitConverter.ToUInt32(pixels, (32 * 65 + x) * 4) & 0xFFFFFF;

        var nearest = Draw(false);
        var filtered = Draw(true);
        Assert.AreEqual(0x00FF00u, Pixel(nearest, 17));
        Assert.AreEqual(0x00FF00u, Pixel(nearest, 47));
        Assert.IsTrue((Pixel(filtered, 17) & 0xFF0000u) != 0 && (Pixel(filtered, 17) & 0x00FF00u) != 0);
        Assert.AreEqual(0u, Pixel(nearest, 5));
        Assert.AreEqual(0u, Pixel(filtered, 5));
        Assert.AreEqual(0xFF0000u, Pixel(nearest, 7));
        CollectionAssert.AreEqual(nearest, Draw(false));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void ServiceIconsStaySmoothWithoutViewportFiltering()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var marker = new CameraInstance { Position = room.GetLocalCenter() };
        room.AddObject(level, marker);
        room.BuildGeometry();
        var camera = new ArcBallCamera(marker.WorldPosition, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        var projection = Matrix4x4.CreateTranslation(-marker.WorldPosition) * Matrix4x4.CreateScale(1.0f / 256.0f) *
            Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 129, 129);

        byte[] Draw(bool bilinear, bool selected)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(129, 129), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false, true,
                false, false, false, EditorMode.FaceEdit, 10, highlighted: selected ? HighlightedObjects.Create(marker) : null,
                selectionTint: Vector4.One, bilinearFilter: bilinear);
            return surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        foreach (bool selected in new[] { false, true })
        {
            var filtered = Draw(true, selected);
            Assert.IsTrue(filtered.Any(value => value != 0));
            CollectionAssert.AreEqual(filtered, Draw(false, selected));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2, 27)]
    [DataRow(TRVersion.Game.TR3, 128)]
    [DataRow(TRVersion.Game.TR3X, 255)]
    public void ARoomSprite_HasTheTintOfItsGame(TRVersion.Game version, int red)
    {
        var level = Level.CreateSimpleLevel();
        level.Settings.GameVersion = version;
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));
        sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(ImageC.Red), Alignment = new RectangleInt2(-128, -128, 128, 128) });
        wad.SpriteSequences.Add(sequence.Id, sequence);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = room.GetLocalCenter();
        room.AddObject(level, new SpriteInstance { Sequence = 1, Frame = 0, Position = center, Color = new Vector3(0.5f, 0.0f, 0.0f) });
        room.BuildGeometry();

        var camera = new ArcBallCamera(center + room.WorldPos, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 700.0f) *
            Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
            default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false, false, false, false, true,
            false, false, false, EditorMode.Lighting, 10, cameraPreview: true);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);
        var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));

        AssertRedIntensity(red, BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF);
    }

    [TestMethod]
    public void CameraPreviewHidesMarkersAndPreservesGameSprites()
    {
        var level = Level.CreateSimpleLevel();
        level.Settings.GameVersion = TRVersion.Game.TR2;
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));
        sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(ImageC.Red), Alignment = new RectangleInt2(-128, -128, 128, 128) });
        wad.SpriteSequences.Add(sequence.Id, sequence);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = room.GetLocalCenter();
        room.AddObject(level, new SpriteInstance { Sequence = 1, Frame = 0, Position = center - Vector3.UnitX * 350.0f, Color = new Vector3(0.5f) });
        var marker = new CameraInstance { Position = center + Vector3.UnitX * 350.0f };
        room.AddObject(level, marker);
        room.BuildGeometry();

        var camera = new ArcBallCamera(center + room.WorldPos, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 700.0f) *
            Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 129, 65);

        (uint Sprite, uint Marker) Sample(bool show, bool preview, EditorMode mode = EditorMode.FaceEdit, bool icons = false)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(129, 65), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false, show,
                false, false, false, mode, 10, useServiceSprites: icons, cameraPreview: preview);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            uint Pixel(int x) => BitConverter.ToUInt32(pixels, (32 * 129 + x) * 4) & 0xFFFFFF;
            return (Pixel(32), Pixel(96));
        }

        Assert.AreEqual((0u, 0u), Sample(false, false));
        Assert.AreNotEqual(0u, Sample(true, false).Marker);
        Assert.AreEqual((0xFF0000u, 0u), Sample(true, true));
        AssertRedIntensity(128, Sample(true, true, EditorMode.Lighting).Sprite);

        marker.Position = center - Vector3.UnitX * 350.0f - Vector3.UnitZ * 150.0f;
        Assert.AreNotEqual(0xFF0000u, Sample(true, false).Sprite);
        Assert.AreEqual(0xFF0000u, Sample(true, true).Sprite);
        Assert.AreNotEqual(0xFF0000u, Sample(true, false, icons: true).Sprite);

        marker.Position += Vector3.UnitZ * 300.0f;
        Assert.AreEqual(0xFF0000u, Sample(true, false, icons: true).Sprite);

        marker.Position -= Vector3.UnitZ * 150.0f;
        var icon = Sample(true, false, icons: true).Sprite;
        Assert.AreNotEqual(0xFF0000u, icon);
        Assert.AreNotEqual(0u, icon);

        var right = center + Vector3.UnitX * 350.0f;
        room.AddObject(level, new SpriteInstance { Sequence = 1, Frame = 0, Position = right });
        var second = new CameraInstance { Position = right + Vector3.UnitZ * 150.0f };
        room.AddObject(level, second);
        marker.Position -= Vector3.UnitZ * 150.0f;
        Assert.AreEqual((icon, 0xFF0000u), Sample(true, false, icons: true));

        marker.Position += Vector3.UnitZ * 300.0f;
        second.Position -= Vector3.UnitZ * 300.0f;
        Assert.AreEqual((0xFF0000u, icon), Sample(true, false, icons: true));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SpritesWithoutAPictureShowAMarkerAndTheOthersOnlyTheirPicture(bool icons)
    {
        var level = Level.CreateSimpleLevel();
        level.Settings.GameVersion = TRVersion.Game.TR2;
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));
        sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(ImageC.Red), Alignment = new RectangleInt2(-16, -16, 16, 16) });
        wad.SpriteSequences.Add(sequence.Id, sequence);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = room.GetLocalCenter();
        var sprite = new SpriteInstance { Sequence = 1, Frame = 0, Position = center };
        room.AddObject(level, sprite);
        room.BuildGeometry();

        var camera = new ArcBallCamera(center + room.WorldPos, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 350.0f) *
            Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        int CoveredPixels(bool show = true, bool preview = false)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false, show,
                false, false, false, EditorMode.Geometry, 10, useServiceSprites: icons, cameraPreview: preview);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            int covered = 0;

            for (int i = 0; i < pixels.Length; i += 4)
                covered += (BitConverter.ToUInt32(pixels, i) & 0xFFFFFF) != 0 ? 1 : 0;

            return covered;
        }

        // The picture is smaller than a marker, so a marker behind it would show.
        int picture = CoveredPixels();
        Assert.AreEqual(CoveredPixels(preview: true), picture);
        Assert.IsTrue(picture is > 0 and < 60, $"{picture}");

        foreach ((int sequenceId, int frame) in new[] { (1, 5), (7, 0), (-1, 0) })
        {
            sprite.Sequence = sequenceId;
            sprite.Frame = frame;
            int marker = CoveredPixels();
            Assert.IsTrue(marker > picture, $"{sequenceId}, {frame}: {marker}");
            Assert.AreEqual(0, CoveredPixels(show: false));
            Assert.AreEqual(0, CoveredPixels(preview: true));
        }

        (sprite.Sequence, sprite.Frame) = (1, 0);
        Assert.AreEqual(picture, CoveredPixels());
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void FlybyPathUpdatesAfterCutsMovementAndSequenceChanges()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var center = room.GetLocalCenter();
        var left = new FlybyCameraInstance { Number = 0, Position = center - Vector3.UnitX * 768.0f };
        var right = new FlybyCameraInstance { Number = 1, Position = center + Vector3.UnitX * 768.0f };
        room.AddObject(level, right);
        room.AddObject(level, left);
        var target = center + room.WorldPos;
        var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
        var projection = Matrix4x4.CreateTranslation(-target + Vector3.UnitZ * 4096.0f) *
            Matrix4x4.CreateOrthographicLeftHanded(2048, 2048, 1, 10000);
        var colors = new SectorColoringInfo(new ColorScheme());
        using var device = CreateDevice();
        using var renderer = new EditorGeometryRenderer(device, new SeamCache());
        using var surface = new OffscreenSurface(device, 257, 257);

        bool CrossesCenter(int sequence)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(257, 257), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false, true,
                false, false, false, EditorMode.FaceEdit, 10, flybyPathSequence: sequence);
            byte[] Draw() => surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection, scene));

            var pixels = Draw();
            CollectionAssert.AreEqual(pixels, Draw(), "Rebuilding the path must preserve the camera pyramids.");

            for (int y = 124; y <= 132; y++)
            {
                if (pixels[(y * 257 + 128) * 4 + 3] != 0)
                    return true;
            }

            return false;
        }

        Assert.IsTrue(CrossesCenter(0));
        Assert.IsFalse(CrossesCenter(-1));
        left.Flags = FlybyPath.FlagCameraCut;
        left.Timer = 1;
        Assert.IsFalse(CrossesCenter(0));
        left.Timer = 3;
        Assert.IsTrue(CrossesCenter(0));
        right.Position += Vector3.UnitY * 512.0f;
        Assert.IsFalse(CrossesCenter(0));
        right.Position -= Vector3.UnitY * 512.0f;
        right.Sequence = 1;
        Assert.IsFalse(CrossesCenter(0));
        left.Sequence = 1;
        Assert.IsTrue(CrossesCenter(1));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void LinesOfExtensions_AreDrawnInTheirRoom()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var center = room.GetLocalCenter();
        var target = center + room.WorldPos;
        var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
        var projection = Matrix4x4.CreateTranslation(-target + Vector3.UnitZ * 4096.0f) *
            Matrix4x4.CreateOrthographicLeftHanded(2048, 2048, 1, 10000);
        using var device = CreateDevice();
        using var renderer = new EditorGeometryRenderer(device, new SeamCache());
        using var surface = new OffscreenSurface(device, 257, 257);

        // More lines than the first buffer has room for.
        MarkLine[] lines = [.. Enumerable.Repeat(new MarkLine(center - Vector3.UnitX * 512.0f, center + Vector3.UnitX * 512.0f, new Vector4(1.0f, 0.0f, 0.0f, 1.0f)), 60000)];

        Assert.IsTrue(IsRed(room));
        Assert.IsFalse(IsRed(new Room(level, 6, 6, Vector3.One)), "A line of a room that is not shown.");
        Assert.IsFalse(IsRed(null));
        AssertNoValidationErrors(device);

        bool IsRed(Room? marked)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(257, 257), projection, room,
                default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false, false, false, false, true,
                false, false, false, EditorMode.FaceEdit, 10, markLines: marked is null ? null : new Dictionary<Room, MarkLine[]> { [marked] = lines }, markRooms: [room]);
            byte[] pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection, scene));

            return Enumerable.Range(127, 3).Any(y => pixels[(y * 257 + 128) * 4 + 3] != 0);
        }
    }

    [TestMethod]
    [DataRow(12, 0x00FF00u)]
    [DataRow(13, 0x0DF200u)]
    public void ImportedGeometryAlphaCutoffMatchesInLevelAndPreview(int alpha, uint blended)
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var image = ImageC.CreateNew(1, 1);
        image.SetPixel(0, 0, 255, 0, 0, (byte)alpha);
        var geometry = ImportTriangle(level, image);
        level.Settings.ImportedGeometries.Add(geometry);
        var instance = new ImportedGeometryInstance { Model = geometry, Position = room.GetLocalCenter() };
        room.AddObject(level, instance);
        room.BuildGeometry();
        var projection = Matrix4x4.CreateScale(1.0f / 128.0f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);
        var camera = new ArcBallCamera(instance.WorldPosition, 0, 0, -1.57f, 1.57f, 1024, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var preview = new WadObjectPreviewRenderer(device);
        using var surface = new OffscreenSurface(device, 65, 65);

        foreach (bool transparency in new[] { true, false })
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65),
                Matrix4x4.CreateTranslation(-instance.WorldPosition) * projection, room,
                default, default, default, colors, false, false, false, false, false, false, true, false,
                false, false, false, EditorMode.FaceEdit, 10, hideTransparentFaces: transparency);
            preview.AlphaTest = transparency;
            var background = new Vector4(0, 1, 0, 1);
            var expected = transparency ? blended : 0xFF0000u;
            var pixels = surface.Draw(background, commands => renderer.RenderFrame(commands, scene, [room]));
            Assert.AreEqual(expected, BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF);
            pixels = surface.Draw(background, commands => preview.Render(commands, geometry, projection));
            Assert.AreEqual(expected, BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF);
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(12, 0x00FF00u)]
    [DataRow(13, 0x00FF00u)]
    [DataRow(127, 0x00FF00u)]
    [DataRow(128, 0xFF0000u)]
    public void ImportedAlphaTestIsPerInstanceWithinOneMeshBatch(int alpha, uint expected)
    {
        var level = Level.CreateSimpleLevel();
        level.Settings.GameVersion = TRVersion.Game.TombEngine;
        var room = level.Rooms[0];
        var image = ImageC.CreateNew(1, 1);
        image.SetPixel(0, 0, 255, 0, 0, (byte)alpha);
        var geometry = ImportTriangle(level, image);
        level.Settings.ImportedGeometries.Add(geometry);
        var center = room.GetLocalCenter();
        var left = new ImportedGeometryInstance { Model = geometry, Position = center - Vector3.UnitX * 256.0f };
        var right = new ImportedGeometryInstance { Model = geometry, Position = center + Vector3.UnitX * 256.0f };
        room.AddObject(level, left);
        room.AddObject(level, right);
        room.BuildGeometry();

        var projection = Matrix4x4.CreateTranslation(-room.WorldPos - center) * Matrix4x4.CreateScale(1.0f / 512.0f) *
            Matrix4x4.CreateTranslation(0, 0, 0.5f);
        var camera = new ArcBallCamera(room.WorldPos + center, 0, 0, -1.57f, 1.57f, 1024, 10, 100000, 1);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
            default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false, false, false, true, false,
            false, false, false, EditorMode.FaceEdit, 10, hideTransparentFaces: true);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);
        uint blended = alpha <= 12 ? 0x00FF00u : (uint)((alpha << 16) | ((255 - alpha) << 8));

        foreach (bool testLeft in new[] { true, false })
        {
            left.UseAlphaTestInsteadOfAlphaBlend = testLeft;
            right.UseAlphaTestInsteadOfAlphaBlend = !testLeft;
            var pixels = surface.Draw(new Vector4(0, 1, 0, 1), commands => renderer.RenderFrame(commands, scene, [room]));
            Assert.AreEqual(testLeft ? expected : blended, BitConverter.ToUInt32(pixels, (32 * 65 + 16) * 4) & 0xFFFFFF);
            Assert.AreEqual(testLeft ? blended : expected, BitConverter.ToUInt32(pixels, (32 * 65 + 48) * 4) & 0xFFFFFF);

            Assert.IsNotNull(geometry.LoadedModel);

            foreach (var instance in new[] { left, right })
            {
                var ray = new Ray(instance.WorldPosition - Vector3.UnitZ, Vector3.UnitZ);
                float nearest = float.PositiveInfinity;
                bool picked = geometry.LoadedModel.TryPick(instance.ObjectMatrix, ray, ref nearest, instance.UseAlphaTestInsteadOfAlphaBlend,
                    hideTransparentFaces: scene.HideTransparentFaces);
                int x = instance == left ? 16 : 48;
                uint pixel = BitConverter.ToUInt32(pixels, (32 * 65 + x) * 4) & 0xFFFFFF;
                Assert.AreEqual(pixel != 0x00FF00u, picked);
            }
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void OffscreenImportAppearsWhenItsScaledEdgeEntersTheViewport()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var geometry = ImportTriangle(level, ImageC.Red);
        level.Settings.ImportedGeometries.Add(geometry);
        var center = room.GetLocalCenter();
        var instance = new ImportedGeometryInstance
        {
            Model = geometry,
            Position = center + Vector3.UnitX * 1024.0f,
            RotationY = 180.0f
        };
        room.AddObject(level, instance);
        room.BuildGeometry();

        var projection = Matrix4x4.CreateTranslation(-room.WorldPos - center) * Matrix4x4.CreateScale(1.0f / 512.0f) *
            Matrix4x4.CreateTranslation(0, 0, 0.5f);
        var camera = new ArcBallCamera(room.WorldPos + center, 0, 0, -1.57f, 1.57f, 1024, 10, 100000, 1);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
            default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false, false, false,
            true, false, false, false, false, EditorMode.FaceEdit, 10);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        uint Sample()
        {
            var pixels = surface.Draw(Vector4.UnitZ, commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (32 * 65 + 58) * 4) & 0xFFFFFF;
        }

        Assert.AreEqual(0x0000FFu, Sample());
        instance.Scale = 8.0f;
        Assert.AreEqual(0xFF0000u, Sample());
        instance.Scale = 1.0f;
        Assert.AreEqual(0x0000FFu, Sample());
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void DisablingImportedGeometryPickingPreservesTheBackgroundAcrossMaterialModes()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var geometry = ImportTriangle(level, ImageC.Red);
        level.Settings.ImportedGeometries.Add(geometry);
        var instance = new ImportedGeometryInstance { Model = geometry, Position = room.GetLocalCenter() };
        room.AddObject(level, instance);
        room.BuildGeometry();
        var camera = new ArcBallCamera(instance.WorldPosition, 0, 0, -1.57f, 1.57f, 1024, 10, 100000, 1);
        var projection = Matrix4x4.CreateTranslation(-instance.WorldPosition) * Matrix4x4.CreateScale(1.0f / 512.0f) *
            Matrix4x4.CreateTranslation(0, 0, 0.5f);
        var colors = new SectorColoringInfo(new ColorScheme());
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        uint Pixel(bool locked, bool transparency)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, colors, false, false, false, false, false, false, true, false,
                false, false, false, EditorMode.FaceEdit, 10, hideTransparentFaces: transparency, disablePickingForImportedGeometry: locked);
            var pixels = surface.Draw(new Vector4(0, 1, 0, 1), commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF;
        }

        Assert.AreEqual(0xFF0000u, Pixel(false, true));
        Assert.AreEqual(0x66FF00u, Pixel(true, true));
        Assert.AreEqual(0x66FF00u, Pixel(true, false));
        Assert.AreEqual(0xFF0000u, Pixel(false, false));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void RoomBoundsFollowTheWholeSelectionIndependentlyOfPortalVisibility()
    {
        var level = Level.CreateSimpleLevel();
        var primary = new Room(level, 4, 4, Vector3.One);
        var secondary = new Room(level, 4, 4, Vector3.One) { Position = new VectorInt3(6, 0, 0) };
        var camera = new ArcBallCamera(primary.GetLocalCenter(), 0, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        var projection = Matrix4x4.CreateTranslation(-5 * Level.SectorSizeUnit, -primary.GetLocalCenter().Y, 0) *
            Matrix4x4.CreateScale(1.0f / (6 * Level.SectorSizeUnit), 1.0f / 4096, 1.0f / 16384) *
            Matrix4x4.CreateTranslation(0, 0, 0.25f);
        using var device = CreateDevice();
        using var renderer = new EditorGeometryRenderer(device, new SeamCache());
        using var surface = new OffscreenSurface(device, 192, 128, antialias: false);

        int[] Edges(bool enabled, IReadOnlyList<Room>? selection)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(192, 128), projection, primary,
                default, default, default, colors, false, false, false, false, false, false, false, false,
                false, false, false, EditorMode.FaceEdit, 10, showRoomBounds: enabled, selectedRooms: selection);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [primary], level, projection, scene));
            return Enumerable.Range(0, 192).Where(x => BitConverter.ToUInt32(pixels, (64 * 192 + x) * 4) == uint.MaxValue).ToArray();
        }

        var both = Edges(true, [primary, secondary]);
        Assert.AreEqual(4, both.Length);
        Assert.AreEqual(16.0, both[0], 1.0);
        Assert.AreEqual(80.0, both[1], 1.0);
        Assert.AreEqual(112.0, both[2], 1.0);
        Assert.AreEqual(176.0, both[3], 1.0);
        CollectionAssert.AreEqual(both[..2], Edges(true, null));
        CollectionAssert.AreEqual(both[..2], Edges(true, [primary]));
        Assert.AreEqual(0, Edges(false, [primary, secondary]).Length);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void SplitRibbonsFollowBuiltFacesAndAdjoiningRoomHeights()
    {
        var level = Level.CreateSimpleLevel();
        var room = new Room(level, 10, 10, Vector3.One);
        var other = new Room(level, 10, 10, Vector3.One) { Position = new VectorInt3(0, 256, -8) };
        level.Rooms[0] = room;
        level.Rooms[1] = other;
        room.AddObject(level, new PortalInstance(new RectangleInt2(1, 0, 8, 0), PortalDirection.WallNegativeZ, other));
        var raised = room.Sectors[3, 3];
        raised.Floor.SetHeight(256);
        raised.ExtraFloorSplits.Add(new SectorSplit(128));
        raised.Ceiling.SetHeight(Room.DefaultHeight - 256);
        raised.ExtraCeilingSplits.Add(new SectorSplit(Room.DefaultHeight - 128));
        other.BuildGeometry();
        room.BuildGeometry();

        using var device = CreateDevice();
        using var renderer = new EditorGeometryRenderer(device, new SeamCache());
        using var surface = new OffscreenSurface(device, 128, 128, antialias: false);
        var colors = new SectorColoringInfo(new ColorScheme());

        byte[] Draw(int z, int split, bool show = true, int height = 256)
        {
            var center = new Vector3(3.5f * Level.SectorSizeUnit, height, (z + 1) * Level.SectorSizeUnit);
            var camera = new ArcBallCamera(center, 0, 0, -1.57f, 1.57f, 1024, 10, 100000, 1);
            var projection = Matrix4x4.CreateTranslation(-center) * Matrix4x4.CreateScale(1.0f / 640, 1.0f / 256, 1.0f / 4096) *
                Matrix4x4.CreateTranslation(0, 0, 0.5f);
            var scene = new RenderScene(level, camera, new System.Drawing.Size(128, 128), projection, room,
                new RectangleInt2(3, z, 3, z), default, default, colors, false, false, false, false, false, false, false, show,
                false, false, false, EditorMode.Geometry, 10, highlightedSplit: split);
            return surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection, scene));
        }

        var wall = Draw(3, 1);
        Assert.AreEqual(uint.MaxValue, BitConverter.ToUInt32(wall, (64 * 128 + 64) * 4));
        CollectionAssert.AreEqual(wall, Draw(0, 1));
        CollectionAssert.AreEqual(wall, Draw(3, 1, height: Room.DefaultHeight - 256));
        CollectionAssert.AreEqual(wall, Draw(3, 2, height: Room.DefaultHeight - 128));
        Assert.IsFalse(Draw(6, 1).Any(value => value != 0));
        Assert.IsFalse(Draw(3, 1, false).Any(value => value != 0));
        Assert.AreEqual(uint.MaxValue, BitConverter.ToUInt32(Draw(3, 2), (96 * 128 + 64) * 4));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void StaticCollisionOverlayTracksScaleRotationAndSelectionWhenTheModelIsHidden()
    {
        var level = Level.CreateSimpleLevel();
        level.Settings.GameVersion = TRVersion.Game.TombEngine;
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        var mesh = CreateMesh();
        mesh.BoundingBox = mesh.CalculateBoundingBox();
        var item = new WadStatic(new WadStaticId(1))
        {
            Mesh = mesh,
            CollisionBox = new BoundingBox(new Vector3(64, -64, -32), new Vector3(192, 64, 32))
        };
        wad.Statics.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var instance = new StaticInstance { WadObjectId = item.Id, Position = room.GetLocalCenter(), Scale = 2.0f };
        room.AddObject(level, instance);

        var camera = new ArcBallCamera(instance.WorldPosition, 0, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        var projection = Matrix4x4.CreateTranslation(-instance.WorldPosition) *
            Matrix4x4.CreateScale(1.0f / 512.0f, 1.0f / 512.0f, 1.0f / 1024.0f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);
        using var device = CreateDevice();
        using var renderer = new EditorGeometryRenderer(device, new SeamCache());
        using var surface = new OffscreenSurface(device, 128, 128, antialias: false);

        int[] Columns(bool selected, uint expectedColor)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(128, 128), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false, false,
                false, false, false, EditorMode.FaceEdit, 10, highlighted: selected ? HighlightedObjects.Create(instance) : null,
                showBoundingBoxes: true, selectionTint: Vector4.One);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection, scene));
            var columns = new List<int>();

            for (int x = 0; x < 128; x++)
            {
                uint pixel = BitConverter.ToUInt32(pixels, (64 * 128 + x) * 4);

                if (pixel == 0)
                    continue;

                Assert.AreEqual(expectedColor, pixel);
                columns.Add(x);
            }

            return columns.ToArray();
        }

        // At eight world units per pixel the scaled local X interval projects to columns 80 through 112.
        var normal = Columns(false, 0xFF00FF00u);
        Assert.AreEqual(2, normal.Length);
        Assert.AreEqual(80.0, normal[0], 1.0);
        Assert.AreEqual(112.0, normal[1], 1.0);

        instance.RotationY = 90.0f;
        var rotated = Columns(true, 0xFFFFFFFFu);
        Assert.AreEqual(2, rotated.Length);
        Assert.AreEqual(56.0, rotated[0], 1.0);
        Assert.AreEqual(72.0, rotated[1], 1.0);

        mesh.BoundingBox = default;
        Assert.AreEqual(0, Columns(false, 0xFF00FF00u).Length);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void GhostHandlesUnfoldFromFloorCenterAndLeaveTheActiveCornerHollow()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var ghost = new GhostBlockInstance { SectorPosition = new VectorInt2(2, 2), SelectedFloor = true };
        room.AddObject(level, ghost);
        var center = ghost.Center(true);
        var camera = new ArcBallCamera(center, 0, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        bool Filled(Vector3 point, float unfold, bool selected = true, bool icons = false, bool preview = false)
        {
            // Clip the opposite face so only the handle at this height can cover the center.
            var projection = Matrix4x4.CreateTranslation(-point) * Matrix4x4.CreateRotationX(MathF.PI / 2.0f) *
                Matrix4x4.CreateScale(1.0f / 256.0f, 1.0f / 256.0f, 1.0f / 512.0f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false, false,
                false, false, false, EditorMode.FaceEdit, 10, highlighted: selected ? HighlightedObjects.Create(ghost) : null,
                showGhostBlocks: true, ghostBlockColor: Vector4.One, ghostBlockUnfold: unfold, useServiceSprites: icons, cameraPreview: preview);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            return pixels[(32 * 65 + 32) * 4 + 3] != 0;
        }

        room.BuildGeometry();
        Assert.IsTrue(Filled(center, 1.0f, selected: false));
        Assert.IsFalse(Filled(center, 1.0f, selected: false, preview: true));
        Assert.IsTrue(Filled(center, 1.0f, selected: false, icons: true));
        Assert.IsFalse(Filled(center, 1.0f, selected: false, icons: true, preview: true));
        Assert.IsTrue(Filled(center, 0.0f));
        Assert.IsFalse(Filled(center, 1.0f));
        var floor = ghost.ControlPositions(true);
        var ceiling = ghost.ControlPositions(false);

        foreach (var corner in floor.Concat(ceiling))
            Assert.IsTrue(Filled(corner, 1.0f));

        ghost.SelectedCorner = SectorEdge.XpZn;
        Assert.IsFalse(Filled(floor[2], 1.0f));
        Assert.IsTrue(Filled(ceiling[2], 1.0f));
        Assert.IsTrue(Filled(floor[1], 1.0f));

        room.RemoveObject(level, ghost);
        renderer.InvalidateRoom(room);
        Assert.IsFalse(Filled(center, 1.0f, selected: false));

        room.AddObject(level, ghost);
        renderer.InvalidateGhostBlocks(room);
        Assert.IsTrue(Filled(center, 1.0f, selected: false));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(DiagonalSplit.XnZp)]
    [DataRow(DiagonalSplit.XpZp)]
    [DataRow(DiagonalSplit.XpZn)]
    [DataRow(DiagonalSplit.XnZn)]
    public void AGhostBlockOnADiagonalWallIsDrawnOverTheOpenHalfOnly(DiagonalSplit split)
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var sector = room.Sectors[2, 2];
        sector.Type = SectorType.Wall;
        sector.Floor.DiagonalSplit = sector.Ceiling.DiagonalSplit = split;

        const int offset = 2 * Level.FullClickHeight;
        var ghost = new GhostBlockInstance
        {
            SectorPosition = new VectorInt2(2, 2),
            Floor = new SectorSurface { XnZp = offset, XpZp = offset, XpZn = offset, XnZn = offset }
        };
        room.AddObject(level, ghost);
        room.BuildGeometry();

        var middle = room.WorldPos + new Vector3(2.5f * Level.SectorSizeUnit, offset + 16.0f, 2.5f * Level.SectorSizeUnit);
        var handles = ghost.ControlPositions(true);
        var towardsWall = (handles[(int)split.GetMainCorner()] - middle) with { Y = 0.0f };
        var camera = new ArcBallCamera(middle, 0, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        bool Drawn(Vector3 point, bool selected)
        {
            // From above, with nothing but the raised surface and the handles in range.
            var projection = Matrix4x4.CreateTranslation(-point) * Matrix4x4.CreateRotationX(MathF.PI / 2.0f) *
                Matrix4x4.CreateScale(1.0f / 256.0f, 1.0f / 256.0f, 1.0f / 256.0f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false, false,
                false, false, false, EditorMode.FaceEdit, 10, highlighted: selected ? HighlightedObjects.Create(ghost) : null,
                showGhostBlocks: true, ghostBlockColor: Vector4.One, ghostBlockUnfold: 1.0f, cameraPreview: true);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
            return pixels[(32 * 65 + 32) * 4 + 3] != 0;
        }

        Assert.IsFalse(Drawn(middle + (towardsWall * 0.4f), selected: false));
        Assert.IsTrue(Drawn(middle - (towardsWall * 0.4f), selected: false));

        // The body ends in front of the wall, so only the handle covers a point that is inside the wall and beside the corner.
        for (int corner = 0; corner < 4; corner++)
        {
            bool hidden = (SectorEdge)corner == split.GetMainCorner();
            Assert.AreEqual(!hidden, Drawn(handles[corner] + (Vector3.Normalize(towardsWall) * 60.0f), selected: true), ((SectorEdge)corner).ToString());
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void FlybyGuideTracksHorizontalFovAndRollAndHidesInPreview()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var flyby = new FlybyCameraInstance { Position = room.GetLocalCenter(), Fov = 90 };
        room.AddObject(level, flyby);
        var camera = new ArcBallCamera(flyby.WorldPosition, 0, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
        var projection = Matrix4x4.CreateTranslation(-flyby.WorldPosition + Vector3.UnitZ * 4096.0f) *
            Matrix4x4.CreateOrthographicLeftHanded(2048, 2048, 1, 10000);
        var colors = new SectorColoringInfo(new ColorScheme());
        using var device = CreateDevice();
        using var renderer = new EditorGeometryRenderer(device, new SeamCache());
        using var surface = new OffscreenSurface(device, 257, 257);

        (int X, int Y) Extent(bool selected, bool preview = false)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(257, 257), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false, true,
                false, false, false, EditorMode.FaceEdit, 10, highlighted: selected ? HighlightedObjects.Create(flyby) : null,
                selectionTint: Vector4.One, cameraPreview: preview);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection, scene));
            int x = 0;
            int y = 0;

            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i + 3] == 0)
                    continue;

                x = Math.Max(x, Math.Abs(i / 4 % 257 - 128));
                y = Math.Max(y, Math.Abs(i / 4 / 257 - 128));
            }

            return (x, y);
        }

        static void AssertExtent(int x, int y, (int X, int Y) actual)
        {
            // A line on a pixel boundary can cover either adjacent pixel.
            Assert.AreEqual((double)x, actual.X, 1.0);
            Assert.AreEqual((double)y, actual.Y, 1.0);
        }

        AssertExtent(96, 81, Extent(true));
        flyby.Fov = 60;
        AssertExtent(56, 81, Extent(true));
        flyby.Roll = 90;
        AssertExtent(81, 56, Extent(true));
        AssertExtent(13, 13, Extent(false));
        Assert.AreEqual((0, 0), Extent(true, true));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, false, false)]
    [DataRow(TRVersion.Game.TR4, false, true)]
    [DataRow(TRVersion.Game.TombEngine, true, false)]
    [DataRow(TRVersion.Game.TombEngine, true, true)]
    public void VolumeMarkersHaveIndependentVisibilityAndOnlyTombEngineDrawsBounds(TRVersion.Game game, bool bounds, bool sphere)
    {
        var level = Level.CreateSimpleLevel();
        level.Settings.GameVersion = game;
        var room = level.Rooms[0];
        var center = room.GetLocalCenter();
        VolumeInstance volume = sphere
            ? new SphereVolumeInstance { Scale = 6.0f }
            : new BoxVolumeInstance { Size = new Vector3(768.0f) };
        volume.Position = center - Vector3.UnitX * 512.0f;
        room.AddObject(level, volume);
        room.AddObject(level, new CameraInstance { Position = center + Vector3.UnitX * 512.0f });
        room.BuildGeometry();
        var camera = new ArcBallCamera(center + room.WorldPos, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 1024.0f) *
            Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 257, 257);

        byte[] Draw(bool volumes, bool others, bool preview = false)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(257, 257), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false, others,
                false, false, false, EditorMode.FaceEdit, 10, showVolumes: volumes, volumeColor: Vector4.One, cameraPreview: preview);
            return surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        bool Changed(byte[] first, byte[] second, int x)
        {
            for (int y = 116; y <= 140; y++)
            {
                int offset = (y * 257 + x - 6) * 4;

                if (!first.AsSpan(offset, 48).SequenceEqual(second.AsSpan(offset, 48)))
                    return true;
            }

            return false;
        }

        var hidden = Draw(false, false);
        var volumesOnly = Draw(true, false);
        var preview = Draw(true, true, true);
        Assert.IsTrue(Changed(volumesOnly, preview, 64));
        Assert.AreEqual(bounds, Changed(hidden, preview, 96));

        // Both shapes span 96 pixels at this scale, centered at x = 64.
        Assert.IsFalse(Changed(hidden, preview, 124));
        Assert.IsFalse(Changed(hidden, volumesOnly, 192));
        Assert.IsTrue(Changed(volumesOnly, Draw(true, true), 192));
        Assert.IsFalse(Changed(hidden, Draw(false, true), 64));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void OnlySelectedServiceIconsShowThroughGeometry()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        var item = new WadStatic(new WadStaticId(1)) { Mesh = CreateMesh() };
        wad.Statics.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = room.GetLocalCenter();
        var left = new CameraInstance { Position = center - Vector3.UnitX * 512.0f };
        var right = new CameraInstance { Position = center + Vector3.UnitX * 512.0f };

        foreach (var marker in new[] { left, right })
        {
            room.AddObject(level, marker);
            room.AddObject(level, new StaticInstance { WadObjectId = item.Id, Position = marker.Position - Vector3.UnitZ * 128.0f });
        }

        room.BuildGeometry();
        var camera = new ArcBallCamera(center + room.WorldPos, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var colors = new SectorColoringInfo(new ColorScheme());
        var projection = Matrix4x4.CreateTranslation(-center - room.WorldPos) * Matrix4x4.CreateScale(1.0f / 1024.0f) *
            Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 257, 257);

        (bool Left, bool Right) Visible(CameraInstance selected)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(257, 257), projection, room,
                default, default, default, colors, false, false, false, false, false, true, false, true,
                false, false, false, EditorMode.FaceEdit, 10, highlighted: HighlightedObjects.Create(selected),
                selectionTint: new Vector4(0.0f, 1.0f, 0.0f, 1.0f));
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));

            bool HasGreen(int centerX)
            {
                for (int y = 116; y <= 140; y++)
                {
                    for (int x = centerX - 12; x <= centerX + 12; x++)
                    {
                        if (pixels[(y * 257 + x) * 4 + 1] > 0)
                            return true;
                    }
                }

                return false;
            }

            return (HasGreen(64), HasGreen(192));
        }

        Assert.AreEqual((true, false), Visible(left));
        Assert.AreEqual((false, true), Visible(right));
        AssertNoValidationErrors(device);
    }

    private static void AssertRedIntensity(int expected, uint rgb)
    {
        Assert.AreEqual(0u, rgb & 0xFFFF);
        Assert.AreEqual((double)expected, rgb >> 16, 1.0);
    }

    private static ImportedGeometry ImportTriangle(Level level, ImageC image, string uv = "0 0 1 0 0 1")
    {
        var geometry = new ImportedGeometry();
        var directory = Directory.CreateTempSubdirectory();

        try
        {
            var info = ImportedGeometryInfo.Default;
            info.Path = Path.Combine(directory.FullName, "marker.mqo");
            image.SaveToFile(Path.Combine(directory.FullName, "triangle.png"));
            ImageC.CreateNew(16, 8).SaveToFile(Path.Combine(directory.FullName, "small.png"));
            File.WriteAllText(info.Path, $$"""
                Metasequoia Document
                Format Text Ver 1.0
                Material 2 {
                    "Small" tex("small.png")
                    "Triangle" col(1 1 1 1) dbls(1) tex("triangle.png")
                }
                Object "Marker" {
                    vertex 3 {
                        -200 -200 0
                        200 -200 0
                        0 200 0
                    }
                    face 1 {
                        3 V(0 1 2) M(1) UV({{uv}})
                    }
                }
                Eof
                """);
            geometry.Update(level.Settings, [], info);
            Assert.IsNull(geometry.LoadException, geometry.LoadException?.ToString());
        }
        finally
        {
            directory.Delete(true);
        }

        Assert.IsNotNull(geometry.LoadedModel);
        return geometry;
    }

    [TestMethod]
    public void NegativeImportedUvsRepeatWithinTheSameTextureInTheLevelAndPreview()
    {
        var image = ImageC.CreateNew(64, 64);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
                image.SetPixel(x, y, (byte)(x < 32 ? 255 : 0), (byte)(y < 32 ? 255 : 0), 0);
        }

        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        // After flipping V and scaling by the second material's 64x64 image, UV equals position / 4.
        var geometry = ImportTriangle(level, image, "-0.78125 1.78125 0.78125 1.78125 0 0.21875");

        level.Settings.ImportedGeometries.Add(geometry);
        var instance = new ImportedGeometryInstance { Model = geometry, Position = room.GetLocalCenter() };
        room.AddObject(level, instance);
        room.BuildGeometry();
        var projection = Matrix4x4.CreateScale(1.0f / 128.0f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);
        var camera = new ArcBallCamera(instance.WorldPosition, 0, 0, -1.57f, 1.57f, 1024, 10, 100000, 1);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65),
            Matrix4x4.CreateTranslation(-instance.WorldPosition) * projection, room,
            default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
            false, false, true, false, false, false, false, EditorMode.FaceEdit, 10);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var preview = new WadObjectPreviewRenderer(device);
        using var surface = new OffscreenSurface(device, 65, 65, antialias: false);

        static void Check(ReadOnlySpan<byte> pixels)
        {
            // At the crossing, bilinear filtering mixes all four corners of the same texture.
            var center = pixels.Slice((32 * 65 + 32) * 4, 4);
            Assert.AreEqual(128.0, center[2], 10.0);
            Assert.AreEqual(128.0, center[1], 10.0);
            Assert.AreEqual(0, center[0]);
            Assert.AreEqual(255, center[3]);
            Assert.AreEqual(0xFF00FF00u, BitConverter.ToUInt32(pixels.Slice((24 * 65 + 24) * 4)));
            Assert.AreEqual(0xFFFFFF00u, BitConverter.ToUInt32(pixels.Slice((24 * 65 + 40) * 4)));
            Assert.AreEqual(0xFF000000u, BitConverter.ToUInt32(pixels.Slice((40 * 65 + 24) * 4)));
            Assert.AreEqual(0xFFFF0000u, BitConverter.ToUInt32(pixels.Slice((40 * 65 + 40) * 4)));
        }

        Check(surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room])));
        Check(surface.Draw(Vector4.Zero, commands => preview.Render(commands, geometry, projection)));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WadFaceSamplesMatchBetweenTheLevelAndPreviewAfterAtlasPacking(bool invalidQuad)
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var image = ImageC.CreateNew(8, 8);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
                image.SetPixel(x, y, (byte)(x == 4 ? 255 : 0), 0, 0);
        }

        var mesh = CreateMesh();
        var face = mesh.Polys[0];
        face.Texture.Texture = new WadTexture(image);
        face.Texture.TexCoord0 = new Vector2(3, 2);
        face.Texture.TexCoord1 = new Vector2(5, 2);
        face.Texture.TexCoord2 = new Vector2(3, 6);
        mesh.Polys[0] = face;

        // A broken face must not contribute partial triangles or shift the following face.
        var broken = face;
        if (invalidQuad)
        {
            broken.Shape = WadPolygonShape.Quad;
            broken.Index3 = mesh.VertexPositions.Count;
        }
        else
            broken.Index2 = -1;

        mesh.Polys.Insert(0, broken);
        var item = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        wad.Statics.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        var center = room.GetLocalCenter();
        room.AddObject(level, new StaticInstance { WadObjectId = item.Id, Position = center });
        room.BuildGeometry();

        var camera = new ArcBallCamera(center, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateScale(1.0f / 512.0f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65),
            Matrix4x4.CreateTranslation(-center - room.WorldPos) * projection, room,
            default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
            false, true, false, false, false, false, false, EditorMode.FaceEdit, 10, bilinearFilter: true);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var preview = new WadObjectPreviewRenderer(device);
        using var surface = new OffscreenSurface(device, 65, 65, antialias: false);
        const int centerRed = (32 * 65 + 32) * 4 + 2;
        byte previewRed = surface.Draw(Vector4.Zero, commands => preview.Render(commands, item, projection))[centerRed];
        byte levelRed = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]))[centerRed];

        // The triangle center samples a quarter of the distance between the two texel centers.
        Assert.AreEqual(64.0, previewRed, 10.0);
        Assert.AreEqual((double)previewRed, levelRed, 12.0);
        Assert.AreEqual(1, WadMeshPicker.PickFace(mesh, new Ray(-Vector3.UnitZ, Vector3.UnitZ)));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void MixedThumbnailBatchPreservesEachObjectsVertexColorMode()
    {
        var mesh = CreateMesh();
        mesh.VertexColors = [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY];
        var item = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        var geometry = ImportTriangle(Level.CreateSimpleLevel(), ImageC.Red);
        Assert.IsNotNull(geometry.LoadedModel);
        var importedMesh = geometry.LoadedModel.Meshes.Single();
        importedMesh.HasVertexColors = true;

        for (int i = 0; i < importedMesh.Vertices.Count; i++)
        {
            var vertex = importedMesh.Vertices[i];
            vertex.Color = Vector3.UnitY;
            importedMesh.Vertices[i] = vertex;
        }

        using var device = CreateDevice();
        using var renderer = new WadObjectPreviewRenderer(device);
        using var surface = new OffscreenSurface(device, 65, 65, antialias: false);
        var projection = Matrix4x4.CreateScale(1.0f / 512.0f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);
        IWadObject[] items = [item, geometry];
        var references = items.Select(obj => surface.Draw(Vector4.Zero, commands => renderer.Render(commands, obj, projection))).ToArray();
        const int center = (32 * 65 + 32) * 4;
        Assert.AreEqual(0xFFFF0000u, BitConverter.ToUInt32(references[0], center));
        Assert.AreEqual(0xFF000000u, BitConverter.ToUInt32(references[1], center));

        int stride = references[0].Length;
        var pixels = new byte[2 * stride];

        for (int order = 0; order < 2; order++)
        {
            surface.DrawBatch(Vector4.Zero, 2, (commands, index) =>
                renderer.Render(commands, items[index ^ order], projection, index), pixels);

            for (int i = 0; i < 2; i++)
                CollectionAssert.AreEqual(references[i ^ order], pixels.AsSpan(i * stride, stride).ToArray());
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void VolumeBoxTintsWhatIsBehindItOnce()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var room = level.Rooms[0];
        var center = room.GetLocalCenter();
        room.AddObject(level, new BoxVolumeInstance { Position = center, Size = new Vector3(1024.0f) });
        room.BuildGeometry();

        var camera = new ArcBallCamera(room.WorldPos + center, 0, 0, -1.57f, 1.57f, 1500, 10, 100000, 1);
        var projection = camera.GetViewProjectionMatrix(65, 65);
        var colors = new SectorColoringInfo(new ColorScheme());
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, 65, 65);

        // A face of the box away from its edges and from the marker at its centre.
        byte Red(bool showVolumes)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(65, 65), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false, true,
                false, false, false, EditorMode.Geometry, 10, showVolumes: showVolumes, volumeColor: new Vector4(1, 0, 0, 1));
            var pixels = surface.Draw(new Vector4(0, 0, 1, 1), commands => renderer.RenderFrame(commands, scene, [room]));
            return pixels[(40 * 65 + 24) * 4 + 2];
        }

        float behind = Red(false);
        // The side that is seen has a shade of its own.
        float expected = 0.83f * 0.6f * 255.0f * 0.55f + behind * 0.45f;
        Assert.AreEqual(expected, Red(true), 3.0f);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void ServiceIconsInsideAVolumeAreNotTintedByIt()
    {
        const int size = 129;
        var level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var room = level.Rooms[0];
        var center = room.GetLocalCenter();
        var marker = new CameraInstance { Position = center + new Vector3(320.0f, 0.0f, 0.0f) };
        room.AddObject(level, marker);
        room.AddObject(level, new BoxVolumeInstance { Position = center, Size = new Vector3(1024.0f) });
        room.BuildGeometry();

        var camera = new ArcBallCamera(room.WorldPos + center, 0, 0, -1.57f, 1.57f, 1500, 10, 100000, 1);
        var projection = camera.GetViewProjectionMatrix(size, size);
        var colors = new SectorColoringInfo(new ColorScheme());
        var clip = Vector4.Transform(new Vector4(marker.WorldPosition, 1.0f), projection);
        int x = (int)((clip.X / clip.W * 0.5f + 0.5f) * size);
        int y = (int)((0.5f - clip.Y / clip.W * 0.5f) * size);
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, size, size);

        uint Pixel(bool showVolumes)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(size, size), projection, room,
                default, default, default, colors, false, false, false, false, false, false, false, true,
                false, false, false, EditorMode.Geometry, 10, showVolumes: showVolumes, volumeColor: new Vector4(1, 0, 0, 1));
            var pixels = surface.Draw(new Vector4(0, 0, 1, 1), commands => renderer.RenderFrame(commands, scene, [room]));
            return BitConverter.ToUInt32(pixels, (y * size + x) * 4);
        }

        Assert.AreEqual(Pixel(false), Pixel(true));
        AssertNoValidationErrors(device);
    }

    private static WadMesh CreateMesh()
    {
        var mesh = new WadMesh { LightingType = WadMeshLightingType.Normals };
        mesh.VertexPositions.AddRange([new(-400, -400, 0), new(400, -400, 0), new(0, 400, 0)]);
        var triangle = new WadPolygon
        {
            Shape = WadPolygonShape.Triangle,
            Index1 = 1,
            Index2 = 2,
            Texture = new TextureArea
            {
                DoubleSided = true,
                Texture = new WadTexture(ImageC.Red),
                TexCoord1 = Vector2.UnitX,
                TexCoord2 = Vector2.UnitY
            }
        };
        mesh.Polys.Add(triangle);
        return mesh;
    }
}
