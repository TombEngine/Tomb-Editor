using System.Numerics;
using TestSupport;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting.Fog;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>The fog of the games in the lighting view, compared with <see cref="FogReference"/> at places all over a picture.</summary>
[TestClass]
public sealed class FogRenderingTests
{
    private const int ImageSize = 64;
    private const byte Texel = 100;

    // The light words of 5 bits, and the steps in which the shader draws them.
    private const float Tolerance = 5.0f;

    private static readonly FogSwitches s_all = new(ShowsBulbs: true, ShowsDistance: true);
    private static readonly LevelFog s_script = new() { Source = LevelFogSource.Script, Color = new Vector3(0.9f, 0.5f, 0.1f) };

    private enum Face
    {
        Normal,
        SeeThrough,
        Additive,
        Object,
        AdditiveObject,
        LitObject
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void BulbsLookAsInTheGame(TRVersion.Game version)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        foreach (Face face in Enum.GetValues<Face>())
        {
            foreach (float light in new[] { 0.5f, 1.0f, 1.75f })
            {
                // Before the camera in the middle of a face that is larger than the bulb, around the camera, and cut by the floor.
                foreach (float height in new[] { 2048.0f, 6144.0f, 300.0f })
                {
                    Room room = CreateRoom(version, face, light);
                    AddBulb(room, height, radius: 1.2f, new Vector3(1.0f, 0.5f, 0.0f));

                    if (height == 300.0f)
                        AddBulb(room, height + 512.0f, radius: 2.0f, new Vector3(0.0f, 0.5f, 1.0f));

                    AssertLooksAsInTheGame(room, face, light, surface, renderer, $"{face}, light {light}, bulb at {height}");
                }
            }
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheDistanceLooksAsInTheGame(TRVersion.Game version)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        // The floor is six sectors away in the middle, and more at the edges. TR2 needs four sectors to take the light 1.0.
        foreach ((float start, float end) in new[] { (5.0f, 13.0f), (-2.0f, 6.0f), (8.0f, 16.0f) })
        {
            LevelFog script = GetScript(version, start, end);

            foreach (Face face in Enum.GetValues<Face>())
            {
                foreach (float light in new[] { 0.5f, 1.0f, 1.75f })
                {
                    if (!HasBrightLight(version, face, light))
                        continue;

                    Room room = CreateRoom(version, face, light);
                    AddBulb(room, 2048.0f, radius: 1.2f, new Vector3(1.0f, 0.5f, 0.0f));

                    AssertLooksAsInTheGame(room, face, light, surface, renderer, $"{face}, light {light}, {start} to {end}", script);
                }
            }
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR3X)]
    public void ASpriteHasTheFogOfItsCenter(TRVersion.Game version)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        Room room = CreateRoom(version, Face.Normal, 1.0f);
        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));
        sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(CreateImage(hasHole: false)), Alignment = new RectangleInt2(-512, -512, 512, 512) });
        var wad = new Wad2 { GameVersion = version };
        wad.SpriteSequences.Add(sequence.Id, sequence);
        room.Level.Settings.Wads.Add(InMemoryWad.Create(wad));

        var sprite = new SpriteInstance { Sequence = 1, Frame = 0, Position = MiddleOf(room) + (Vector3.UnitY * 1024.0f), Color = Vector3.One };
        room.AddObject(room.Level, sprite);

        LevelFog script = GetScript(version, 4.0f, 12.0f);
        ArcBallCamera camera = CreateCamera(room);
        byte[] picture = Draw(room, camera, surface, renderer, SceneFog.Create(room.Level, false, script, s_all, camera.GetPosition(), isGameView: true));
        Vector3 center = room.WorldPos + sprite.Position;

        foreach (int x in new[] { 30, 32, 34 })
        {
            Vector3 expected = FogReference.Shade(version, new(new Vector3(Texel / 255.0f), 1.0f), center, camera.GetPosition(), camera.GetPosition().Y - center.Y, [], GetDistance(version, script));
            AssertClose(expected, Pixel(picture, x, ImageSize / 2), $"{x}");
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    public void OnlyTombEngineHasTheFogOfABulbOnTheHorizon(TRVersion.Game version)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        Level level = Level.CreateSimpleLevel(version);
        Room room = level.Rooms[0];

        // A plate below the camera, which is drawn around it however far it is.
        AddMoveable(level, level.Settings.Engine.Wads.HorizonSlot!.Value, CreateQuad(BlendMode.Normal, 4096.0f, -1024.0f));
        AddBulb(room, 2048.0f, radius: 1.2f, new Vector3(1.0f, 0.5f, 0.0f));

        ArcBallCamera camera = CreateCamera(room);
        Vector3 eye = camera.GetPosition();
        SceneFog fog = SceneFog.Create(level, false, s_script with { Range = (0.0f, 1.0f) }, s_all, eye, isGameView: true)!;
        byte[] picture = Draw(room, camera, surface, renderer, fog, showHorizon: true, showRooms: false);
        FogBulb bulb = FogBulb.FromLight(room.Objects.OfType<LightInstance>().Single(), level.Settings.Engine, Vector3.Zero)!.Value;
        var texel = new Vector3(Texel / 255.0f);

        foreach (int x in new[] { 4, 24, 28, 32 })
        {
            Vector3 expected = texel;

            if (version == TRVersion.Game.TombEngine)
            {
                // The line of sight goes on through the whole bulb, and the horizon loses more of its light than a room.
                float away = Vector3.Cross(PointAt(camera, room, x, 32) - eye, bulb.Center - eye).Length() / Vector3.Distance(PointAt(camera, room, x, 32), eye);
                float inside = 2.0f * MathF.Sqrt(MathF.Max((bulb.Radius * bulb.Radius) - (away * away), 0.0f)) * bulb.Strength;
                expected = (texel * MathF.Max(1.0f - (MathF.Min(inside, 1.0f) * 1.4f), 0.0f)) + (bulb.Color * inside);
            }

            AssertClose(expected, Pixel(picture, x, 32), $"{x}");
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void WithoutFogThePictureIsTheSame()
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        foreach (Face face in Enum.GetValues<Face>())
        {
            Room room = CreateRoom(TRVersion.Game.TombEngine, face, 1.75f);
            ArcBallCamera camera = CreateCamera(room);
            byte[] before = Draw(room, camera, surface, renderer, null);

            // A bulb that shows nowhere, so that the shaders take the way of the fog.
            LightInstance bulb = AddBulb(room, 1024.0f, radius: 1.0f, Vector3.One);
            bulb.Position += Vector3.UnitX * 100000.0f;
            SceneFog fog = SceneFog.Create(room.Level, false, LevelFog.Unknown, s_all, camera.GetPosition(), isGameView: false)!;
            byte[] beside = Draw(room, camera, surface, renderer, fog);

            for (int i = 0; i < before.Length; i++)
                Assert.AreEqual(before[i], beside[i], 1.0f, $"{face} {i}");

            // After a picture with fog, one without it is what it was.
            bulb.Position -= Vector3.UnitX * 100000.0f;
            CollectionAssert.AreNotEqual(before, Draw(room, camera, surface, renderer, SceneFog.Create(room.Level, false, LevelFog.Unknown, s_all, camera.GetPosition(), isGameView: false)));
            CollectionAssert.AreEqual(before, Draw(room, camera, surface, renderer, null));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ASelectedObjectShowsItsSelectionInTheFog(TRVersion.Game version)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        foreach (Face face in new[] { Face.Object, Face.AdditiveObject, Face.LitObject })
        {
            Room room = CreateRoom(version, face, light: 1.75f);
            AddBulb(room, 2048.0f, radius: 1.2f, new Vector3(1.0f, 0.5f, 0.0f)).Intensity = 2.0f;
            ArcBallCamera camera = CreateCamera(room);
            SceneFog? fog = SceneFog.Create(room.Level, false, GetScript(version, 0.0f, 4.0f), s_all, camera.GetPosition(), isGameView: true);
            PositionBasedObjectInstance selected = room.Objects.OfType<PositionBasedObjectInstance>().Single(static instance => instance is MoveableInstance or StaticInstance);

            Assert.IsNotNull(fog);
            Vector3 plain = Pixel(Draw(room, camera, surface, renderer, fog, showRoomLights: true), 34, 36);
            Vector3 withoutFog = Pixel(Draw(room, camera, surface, renderer, null, showRoomLights: true, selected: selected), 34, 36);
            Vector3 withFog = Pixel(Draw(room, camera, surface, renderer, fog, showRoomLights: true, selected: selected), 34, 36);

            Assert.AreNotEqual(plain, withFog, $"{face}");
            Assert.AreEqual(withoutFog, withFog, $"{face}");
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void WhatTheEditorDrawsHasNoFog()
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        // The fog hides everything.
        LevelFog script = s_script with { Range = (0.0f, 1.0f) };
        Room room = CreateRoom(TRVersion.Game.TombEngine, Face.Normal, 1.0f);
        ArcBallCamera camera = CreateCamera(room);
        SceneFog fog = SceneFog.Create(room.Level, false, script, s_all, camera.GetPosition(), isGameView: true)!;
        Vector3 plain = Pixel(Draw(room, camera, surface, renderer, fog), 32, 32);

        AssertClose(s_script.Color!.Value, plain, "All fog");

        // The highlight adds a fifth of white on top.
        Vector3 highlighted = Pixel(Draw(room, camera, surface, renderer, fog, highlight: new RectangleInt2(0, 0, 100, 100)), 32, 32);
        AssertClose(Vector3.Min(plain + new Vector3(0.2f), Vector3.One), highlighted, "Highlight");

        // A face without a texture shows its sector color.
        Room untextured = Level.CreateSimpleLevel(TRVersion.Game.TombEngine).Rooms[0];
        CollectionAssert.AreEqual(Draw(untextured, camera, surface, renderer, null), Draw(untextured, camera, surface, renderer, fog));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ASelectionInTheFogKeepsTheFogAndTheBrightLight(TRVersion.Game version)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry()) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        Room room = CreateRoom(version, Face.Normal, light: 1.75f);
        AddBulb(room, 2048.0f, radius: 1.2f, new Vector3(0.5f, 0.3f, 0.0f));
        ArcBallCamera camera = CreateCamera(room);
        SceneFog? fog = SceneFog.Create(room.Level, false, GetScript(version, 0.0f, 16.0f), s_all, camera.GetPosition(), isGameView: true);
        byte[] plain = Draw(room, camera, surface, renderer, fog);
        byte[] selected = Draw(room, camera, surface, renderer, fog, selection: new RectangleInt2(0, 0, 100, 100));
        Vector4 color = new ColorScheme().ColorSelection;
        int compared = 0;

        for (int y = 3; y < ImageSize; y += 4)
        {
            for (int x = 2; x < ImageSize; x += 4)
            {
                Vector3 point = PointAt(camera, room, x, y);

                // The lines around the sectors have the color of the selection.
                if (IsNearLine(point.X) || IsNearLine(point.Z))
                    continue;

                Vector3 filled = Pixel(plain, x, y) + (new Vector3(color.X, color.Y, color.Z) * 0.1f);
                Vector3 expected = filled - new Vector3(MathF.Max(MathF.Max(MathF.Max(filled.X, filled.Y), filled.Z) - 1.0f, 0.0f));
                AssertClose(expected, Pixel(selected, x, y), $"{version}, at {x}, {y}");
                compared++;
            }
        }

        Assert.IsTrue(compared > 20, $"{compared}");
        AssertNoValidationErrors(device);

        static bool IsNearLine(float place)
            => MathF.Abs((place / 1024.0f) - MathF.Round(place / 1024.0f)) < 0.2f;
    }

    // A game whose fog lowers the light takes from all the light of a room, also from what is too bright to show.
    private static bool HasBrightLight(TRVersion.Game version, Face face, float light)
        => light <= EngineSpec.Of(version).Lights.MaxRoomLight
            || (EngineSpec.Of(version).Fog.DistanceFormula == DistanceFogFormula.LowersLightByDepth && face is Face.Normal or Face.SeeThrough or Face.Additive);

    private static void AssertLooksAsInTheGame(Room room, Face face, float light, OffscreenSurface surface, LevelRenderer renderer, string message, LevelFog? script = null)
    {
        script ??= s_script;

        TRVersion.Game version = room.Level.Settings.GameVersion;
        bool showsDistance = script.Range is not null;
        ArcBallCamera camera = CreateCamera(room);
        Vector3 eye = camera.GetPosition();
        SceneFog? fog = SceneFog.Create(room.Level, false, script, s_all with { ShowsDistance = showsDistance }, eye, isGameView: true);
        byte[] picture = Draw(room, camera, surface, renderer, fog, showRoomLights: face == Face.LitObject);
        FogBulb[] bulbs = [.. room.Objects.OfType<LightInstance>().Select(bulb => FogBulb.FromLight(bulb, room.Level.Settings.Engine, script.Color ?? Vector3.Zero)).OfType<FogBulb>()];
        bool isObject = face is Face.Object or Face.AdditiveObject or Face.LitObject;

        // An object without the light of the room lights has a light of 1.0 at most.
        var shown = new FogReference.Surface(new Vector3(Texel / 255.0f), face is Face.Object or Face.AdditiveObject ? 1.0f : light, face is Face.Additive or Face.AdditiveObject);

        for (int y = 3; y < ImageSize; y += 19)
        {
            for (int x = 2; x < ImageSize; x += 5)
            {
                Vector3 point = PointAt(camera, room, x, y, isObject ? 512.0f : 0.0f);

                if (isObject && !IsOnQuad(point - room.WorldPos - MiddleOf(room)))
                    continue;

                Vector3 expected = FogReference.Shade(version, shown, point, eye, eye.Y - point.Y, bulbs, showsDistance ? GetDistance(version, script) : null);
                AssertClose(expected, Pixel(picture, x, y), $"{version}, {message}, at {x}, {y}");
            }
        }
    }

    private static bool IsOnQuad(Vector3 position)
        => MathF.Abs(position.X) < 1500.0f && MathF.Abs(position.Z) < 1500.0f;

    // With bulbs the distance of TR4 is black, and a classic game without a script has no other color.
    private static DistanceFog GetDistance(TRVersion.Game version, LevelFog script)
        => new(version.Native() == TRVersion.Game.TR4 ? Vector3.Zero : script.Color ?? Vector3.Zero, script.Range!.Value.Start, script.Range.Value.End);

    private static LevelFog GetScript(TRVersion.Game version, float start, float end)
        => s_script with { Range = (start, end), Color = EngineSpec.Of(version).Fog.Script == FogScript.None ? null : s_script.Color };

    private static void AssertClose(Vector3 expected, Vector3 actual, string message)
    {
        expected = Vector3.Clamp(expected, Vector3.Zero, Vector3.One) * 255.0f;
        actual *= 255.0f;

        for (int i = 0; i < 3; i++)
            Assert.AreEqual(expected[i], actual[i], Tolerance, $"{message}: {expected} and {actual}");
    }

    private static Vector3 Pixel(byte[] picture, int x, int y)
    {
        int start = ((y * ImageSize) + x) * 4;
        return new Vector3(picture[start + 2], picture[start + 1], picture[start]) / 255.0f;
    }

    // The camera of the tests looks straight down on the middle of the room from six sectors above the floor.
    private static ArcBallCamera CreateCamera(Room room)
        => new(room.WorldPos + MiddleOf(room), MathF.PI / 2.0f, 0, -1.6f, 1.6f, 6.0f * Level.SectorSizeUnit, 10, 100000, 0.9f);

    private static Vector3 MiddleOf(Room room)
        => new Vector3(room.NumXSectors, 0.0f, room.NumZSectors) * Level.HalfSectorSizeUnit;

    // Where the line of sight of a pixel meets a level plane in the room.
    private static Vector3 PointAt(ArcBallCamera camera, Room room, int x, int y, float height = 0.0f)
    {
        Matrix4x4.Invert(camera.GetViewProjectionMatrix(ImageSize, ImageSize), out Matrix4x4 inverse);
        var onScreen = new Vector4((((x + 0.5f) / ImageSize) * 2.0f) - 1.0f, 1.0f - (((y + 0.5f) / ImageSize) * 2.0f), 0.5f, 1.0f);
        Vector4 behind = Vector4.Transform(onScreen, inverse);
        Vector3 eye = camera.GetPosition();
        Vector3 direction = (new Vector3(behind.X, behind.Y, behind.Z) / behind.W) - eye;
        return eye + (direction * ((room.WorldPos.Y + height - eye.Y) / direction.Y));
    }

    private static byte[] Draw(Room room, ArcBallCamera camera, OffscreenSurface surface, LevelRenderer renderer, SceneFog? fog, bool showHorizon = false, bool showRooms = true, RectangleInt2? highlight = null, bool showRoomLights = false, PositionBasedObjectInstance? selected = null, RectangleInt2? selection = null)
    {
        var scene = new RenderScene(room.Level, camera, new System.Drawing.Size(ImageSize, ImageSize), camera.GetViewProjectionMatrix(ImageSize, ImageSize), room,
            selection ?? default, highlight ?? new RectangleInt2(-1, -1, -1, -1), default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
            true, true, true, true, false, false, showHorizon, EditorMode.Lighting, 0.0f, cameraPreview: true, showRealTintForObjects: true, showRoomLightsOnObjects: showRoomLights,
            highlighted: selected is null ? null : HighlightedObjects.Create(selected), selectionTint: new Vector4(1.0f, 0.0f, 0.0f, 1.0f), fog: fog);

        return surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, showRooms ? [room] : []));
    }

    private static LightInstance AddBulb(Room room, float height, float radius, Vector3 color)
    {
        var bulb = new LightInstance(LightType.FogBulb)
        {
            Position = MiddleOf(room) + new Vector3(200.0f, height, 100.0f),
            Color = color,
            Intensity = 1.0f,
            OuterRange = radius
        };

        room.AddObject(room.Level, bulb);
        return bulb;
    }

    // A room whose floor has a gray texture and a light, or shows nothing with a quad over it.
    private static Room CreateRoom(TRVersion.Game version, Face face, float light)
    {
        Level level = Level.CreateSimpleLevel(version);
        Room room = level.Rooms[0];

        switch (face)
        {
            case Face.Object or Face.AdditiveObject:
                AddMoveable(level, 50, CreateQuad(face == Face.Object ? BlendMode.Normal : BlendMode.Additive, 1536.0f, 0.0f));
                room.AddObject(level, new MoveableInstance { WadObjectId = new WadMoveableId(50), Position = MiddleOf(room) + (Vector3.UnitY * 512.0f) });
                room.Properties.AmbientLight = Vector3.One;
                TextureFloor(room, BlendMode.Normal, isInvisible: true);
                break;

            case Face.LitObject:
                level.Settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(1, true, false, false, false, level.Settings));
                AddStatic(level, 1, CreateQuad(BlendMode.Normal, 1536.0f, 0.0f));
                room.Properties.AmbientLight = new Vector3(light);
                room.AddObject(level, new StaticInstance { WadObjectId = new WadStaticId(1), Position = MiddleOf(room) + (Vector3.UnitY * 512.0f) });
                TextureFloor(room, BlendMode.Normal, isInvisible: true);
                break;

            default:
                TextureFloor(room, face switch { Face.Additive => BlendMode.Additive, Face.SeeThrough => BlendMode.AlphaTest, _ => BlendMode.Normal }, isInvisible: false);
                break;
        }

        room.BuildGeometry();

        room.Drawn.ColorSpan.Fill(new Vector3(light));

        return room;
    }

    private static void TextureFloor(Room room, BlendMode blendMode, bool isInvisible)
    {
        var texture = new TextureArea
        {
            Texture = isInvisible ? TextureInvisible.Instance : new WadTexture(CreateImage(blendMode == BlendMode.AlphaTest)),
            TexCoord0 = new Vector2(8, 8),
            TexCoord1 = new Vector2(48, 8),
            TexCoord2 = new Vector2(48, 48),
            TexCoord3 = new Vector2(8, 48),
            BlendMode = blendMode
        };

        for (int z = 1; z < room.NumZSectors - 1; z++)
        {
            for (int x = 1; x < room.NumXSectors - 1; x++)
                room.Sectors[x, z].SetFaceTexture(SectorFace.Floor, texture);
        }
    }

    // A plain gray, with a hole at its edge that no face shows but that makes it a texture with holes.
    private static ImageC CreateImage(bool hasHole)
    {
        ImageC image = ImageC.CreateNew(64, 64);
        image.Fill(new ColorC(Texel, Texel, Texel));

        if (hasHole)
            image.SetPixel(48, 20, 0, 0, 0, 0);

        return image;
    }

    private static void AddMoveable(Level level, uint slot, WadMesh mesh)
    {
        var item = new WadMoveable(new WadMoveableId(slot));
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };

        item.Bones.Add(new WadBone { Mesh = mesh });
        wad.Moveables.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
    }

    private static void AddStatic(Level level, uint slot, WadMesh mesh)
    {
        var item = new WadStatic(new WadStaticId(slot)) { Mesh = mesh };
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };

        wad.Statics.Add(item.Id, item);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
    }

    private static WadMesh CreateQuad(BlendMode blendMode, float halfSize, float height)
    {
        var mesh = new WadMesh();

        foreach ((float x, float z) in new[] { (-halfSize, halfSize), (halfSize, halfSize), (halfSize, -halfSize), (-halfSize, -halfSize) })
        {
            mesh.VertexPositions.Add(new Vector3(x, height, z));
            mesh.VertexNormals.Add(Vector3.UnitY);
        }

        mesh.Polys.Add(new WadPolygon
        {
            Shape = WadPolygonShape.Quad,
            Index0 = 0,
            Index1 = 1,
            Index2 = 2,
            Index3 = 3,
            Texture = new TextureArea
            {
                Texture = new WadTexture(CreateImage(hasHole: false)),
                TexCoord0 = new Vector2(8, 8),
                TexCoord1 = new Vector2(48, 8),
                TexCoord2 = new Vector2(48, 48),
                TexCoord3 = new Vector2(8, 48),
                BlendMode = blendMode
            }
        });

        return mesh;
    }
}
