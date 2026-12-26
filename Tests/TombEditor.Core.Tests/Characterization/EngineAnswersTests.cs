using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Rendering;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// What the views and the documents of the editor answer for each engine: the colors of objects, the shading of rooms, the pictures of the atlas, the horizon and the skin of Lara, and the step height.
/// </summary>
/// <remarks>The golden is <c>Characterization/Goldens/EngineAnswers.txt</c>; see <see cref="EngineTable"/> for its form and how it is written again.</remarks>
[TestClass]
public sealed class EngineAnswersTests
{
    // Enough slots for the horizons and the skins of every engine.
    private const uint SlotCount = 600;

    // The room light mode stands behind the camera, five vectors and three numbers of the parameters of the room view.
    private const int RoomLightModeOffset = 172;

    // The tint of an instance stands behind its matrix, and the tint of the bones with normals behind the tint.
    private const int TintOffset = 64;
    private const int NormalTintOffset = 80;

    private static readonly Vector3 s_objectColor = new(0.8f, 0.45f, 0.3f);
    private static readonly Vector3 s_ambientLight = new(0.6f, 0.35f, 0.2f);

    [TestMethod]
    public void TheViewsAndTheDocumentAnswerEveryEngineQuestionAsTheTableSays()
    {
        CatalogSetup.EnsureLoaded();

        var table = new EngineTable();

        AskAboutObjectColors(table);
        AskAboutRooms(table);
        AskAboutWads(table);
        AskAboutMarkers(table);
        AskAboutHeights(table);

        table.Verify(Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Core.Tests", "Characterization", "Goldens"), "EngineAnswers");
    }

    private static void AskAboutObjectColors(EngineTable table)
    {
        table.Section("3D view: the colors of objects");

        table.Ask("static: the tint, not lit", static engine => TintOfStatic(engine, WadMeshLightingType.VertexColors, static _ => null, EditorMode.FaceEdit, true));
        table.Ask("moveable: the tint, not lit", static engine => TintOfMoveable(engine, false, TintOffset, EditorMode.FaceEdit, true));
        table.Ask("imported geometry: the tint, not lit", static engine => TintOfImported(engine, ImportedGeometryLightingModel.VertexColors, EditorMode.FaceEdit, true));

        foreach ((string shading, EditorMode mode, bool realTint) in new[] { ("lit", EditorMode.Lighting, false), ("lit with real tint", EditorMode.Lighting, true) })
        {
            foreach (WadMeshLightingType lighting in Enum.GetValues<WadMeshLightingType>())
            {
                foreach ((string merge, Func<LevelSettings, AutoStaticMeshMergeEntry?> entry) in s_merges)
                    table.Ask($"static with {lighting}, {merge}: the tint, {shading}", engine => TintOfStatic(engine, lighting, entry, mode, realTint));
            }

            table.Ask($"moveable with vertex colors: the tint of its colored parts, {shading}", engine => TintOfMoveable(engine, true, TintOffset, mode, realTint));
            table.Ask($"moveable with vertex colors: the tint of its lit parts, {shading}", engine => TintOfMoveable(engine, true, NormalTintOffset, mode, realTint));
            table.Ask($"moveable with normals: the tint of its colored parts, {shading}", engine => TintOfMoveable(engine, false, TintOffset, mode, realTint));
            table.Ask($"moveable with normals: the tint of its lit parts, {shading}", engine => TintOfMoveable(engine, false, NormalTintOffset, mode, realTint));

            foreach (ImportedGeometryLightingModel model in Enum.GetValues<ImportedGeometryLightingModel>())
                table.Ask($"imported geometry with {model}: the tint, {shading}", engine => TintOfImported(engine, model, mode, realTint));
        }

        table.Ask("imported geometry that asks for the alpha test is drawn with it",
            static engine => Imported(engine, static instance => instance.UseAlphaTestInsteadOfAlphaBlend = true, EditorMode.FaceEdit, false, NormalTintOffset).X > 0.0f);
    }

    private static readonly (string Name, Func<LevelSettings, AutoStaticMeshMergeEntry?> Entry)[] s_merges =
    [
        ("not merged", static _ => null),
        ("merged", static settings => new AutoStaticMeshMergeEntry(1, true, false, false, false, settings)),
        ("merged without its shades", static settings => new AutoStaticMeshMergeEntry(1, true, false, false, true, settings)),
        ("merged with its color as the ambient light", static settings => new AutoStaticMeshMergeEntry(1, true, false, true, false, settings))
    ];

    private static void AskAboutRooms(EngineTable table)
    {
        table.Section("3D view: the rooms");

        foreach (bool precise in new[] { false, true })
        {
            table.Ask($"the light of rooms, with 32-bit lighting {(precise ? "on" : "off")}", engine =>
            {
                Level level = NewLevel(engine);

                level.Settings.Room32BitLighting = precise;

                int mode = MemoryMarshal.Read<int>(Drawn(level, EditorMode.Lighting, false).Written("RoomViewParams")[RoomLightModeOffset..]);

                return mode switch
                {
                    0 => "exact",
                    1 => "32 steps",
                    2 => "gray",
                    _ => mode
                };
            });
        }

        table.Ask("the widest texture of a face, in pixels, that is not drawn as out of bounds", static engine => new[] { 256, 257, 1024, 1025 }.Last(width => !IsOutOfBounds(engine, width)));
    }

    private static void AskAboutWads(EngineTable table)
    {
        table.Section("Views: the objects of the wads");

        table.Ask("3D view: the slot that is drawn as the horizon", static engine =>
        {
            RecordingDevice device = Drawn(WithEverySlot(engine), EditorMode.FaceEdit, false);
            int horizon = device.Drawn.ToList().IndexOf("SkyboxInstance");

            return horizon < 0 ? "none" : SlotOf(device.Drawn[horizon - 1]);
        });

        table.Ask("look at the level: the slots that make the background of the horizon", static engine =>
        {
            var slots = new List<uint>();

            for (uint slot = 0; slot < SlotCount; slot++)
            {
                Level level = NewLevel(engine, Wad(new WadMoveable(new WadMoveableId(slot))));

                if (new LookRequest(level, default!, 1, 1, new LookOptions()).Background == Vector4.UnitW)
                    slots.Add(slot);
            }

            return slots;
        });

        table.Ask("views: the slot whose meshes Lara has", static engine =>
        {
            Level level = WithEverySlot(engine);
            float nearest = float.PositiveInfinity;

            return new WadSceneGeometry().TryPick(level.Settings.WadTryGetMoveable(WadMoveableId.Lara), level.Settings, Matrix4x4.Identity, new Ray(-Vector3.UnitZ, Vector3.UnitZ), ref nearest)
                ? (int)MathF.Round(nearest) - 1
                : "none";
        });

        table.Ask("views: the skinned mesh of a moveable is shown", static engine =>
        {
            var moveable = new WadMoveable(new WadMoveableId(1)) { Skin = MeshAt(5.0f, ImageC.Red) };
            float nearest = float.PositiveInfinity;

            moveable.Bones.Add(new WadBone { Mesh = new WadMesh() });

            return new WadSceneGeometry().TryPick(moveable, NewLevel(engine, Wad(moveable)).Settings, Matrix4x4.Identity, new Ray(-Vector3.UnitZ, Vector3.UnitZ), ref nearest);
        });

        table.Ask("atlas: holds the textures of skinned meshes", static engine =>
        {
            var moveable = new WadMoveable(new WadMoveableId(1)) { Skin = MeshAt(0.0f, Picture(16)) };

            return IsInAtlas(NewLevel(engine, Wad(moveable)), moveable.Skin.Polys[0].Texture.Texture);
        });

        table.Ask("atlas: holds the sprites", static engine =>
        {
            var sprite = new WadSprite { Texture = new WadTexture(Picture(16)) };
            var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));
            Wad2 wad = Wad();

            sequence.Sprites.Add(sprite);
            wad.SpriteSequences.Add(sequence.Id, sequence);

            return IsInAtlas(NewLevel(engine, wad), sprite.Texture);
        });
    }

    private static void AskAboutMarkers(EngineTable table)
    {
        table.Section("3D view: the markers");

        table.Ask("a light that casts dynamic shadows has a shadow under its icon", static engine => IconBytes(engine, true) > IconBytes(engine, false));

        table.Ask("the body of a volume is drawn", static engine =>
        {
            Level level = NewLevel(engine);
            int without = Drawn(level, EditorMode.Geometry, false).Written("EditorGeometryTriVertices").Length;

            level.Rooms[0].AddObject(level, new BoxVolumeInstance { Position = level.Rooms[0].GetLocalCenter(), Size = new Vector3(1024.0f) });

            return Drawn(level, EditorMode.Geometry, false).Written("EditorGeometryTriVertices").Length > without;
        });
    }

    private static void AskAboutHeights(EngineTable table)
    {
        table.Section("Document: heights and new levels");

        foreach (bool forEveryEngine in new[] { false, true })
        {
            table.Ask($"heights finer than a click are allowed, with step heights for every engine {(forEveryEngine ? "on" : "off")}",
                engine => OfDocument(engine, forEveryEngine, static document => document.IsPreciseGeometryAllowed));

            table.Ask($"the height that a step moves, with a step height of 32 and step heights for every engine {(forEveryEngine ? "on" : "off")}",
                engine => OfDocument(engine, forEveryEngine, static document => document.IncrementReference));
        }

        table.Ask("the engine of new levels, before the user chooses one", static _ => GeneralSettings.DefaultGameVersion.DefaultValue);
    }

    private static object? OfDocument(TRVersion.Game engine, bool forEveryEngine, Func<ILevelDocument, object?> read)
    {
        using var rig = new DocumentsRig(NewLevel(engine));

        rig.Settings.SetAsync(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines, forEveryEngine).GetAwaiter().GetResult();
        rig.Settings.SetAsync(GeneralSettings.StepHeight, 32).GetAwaiter().GetResult();

        return read(rig.Document);
    }

    private static string TintOfStatic(TRVersion.Game engine, WadMeshLightingType lighting, Func<LevelSettings, AutoStaticMeshMergeEntry?> entry, EditorMode mode, bool realTint)
    {
        var item = new WadStatic(new WadStaticId(1)) { Mesh = MeshAt(0.0f, ImageC.Red) };
        Wad2 wad = Wad();

        item.Mesh.LightingType = lighting;
        wad.Statics.Add(item.Id, item);

        Level level = NewLevel(engine, wad);

        if (entry(level.Settings) is { } merge)
            level.Settings.AutoStaticMeshMerges.Add(merge);

        AddToCenter(level, new StaticInstance { WadObjectId = item.Id, Color = s_objectColor });

        return Describe(Tint(Drawn(level, mode, realTint), TintOffset));
    }

    private static string TintOfMoveable(TRVersion.Game engine, bool colored, int offset, EditorMode mode, bool realTint)
    {
        var moveable = new WadMoveable(new WadMoveableId(1));

        moveable.Bones.Add(new WadBone { Mesh = MeshAt(0.0f, ImageC.Red) });
        moveable.Bones[0].Mesh.LightingType = colored ? WadMeshLightingType.VertexColors : WadMeshLightingType.Normals;

        Level level = NewLevel(engine, Wad(moveable));

        AddToCenter(level, new MoveableInstance { WadObjectId = moveable.Id, Color = s_objectColor });

        return Describe(Tint(Drawn(level, mode, realTint), offset));
    }

    private static string TintOfImported(TRVersion.Game engine, ImportedGeometryLightingModel model, EditorMode mode, bool realTint)
        => Describe(Imported(engine, instance =>
        {
            instance.LightingModel = model;
            instance.Color = s_objectColor;
        }, mode, realTint, TintOffset));

    private static Vector4 Imported(TRVersion.Game engine, Action<ImportedGeometryInstance> change, EditorMode mode, bool realTint, int offset)
    {
        Level level = NewLevel(engine);
        var instance = new ImportedGeometryInstance { Model = ImportTriangle(level) };

        change(instance);
        AddToCenter(level, instance);

        return Tint(Drawn(level, mode, realTint), offset);
    }

    // The buffer of a moveable is named after it.
    private static object SlotOf(string buffer)
        => Enumerable.Range(0, (int)SlotCount).First(slot => buffer == "Moveable:" + new WadMoveableId((uint)slot));

    private static void AddToCenter(Level level, PositionBasedObjectInstance instance)
    {
        instance.Position = level.Rooms[0].GetLocalCenter();
        level.Rooms[0].AddObject(level, instance);
    }

    private static Vector4 Tint(RecordingDevice device, int offset)
        => MemoryMarshal.Read<Vector4>(device.Written("ObjectInstances")[offset..]);

    // The last number of a tint says how the shader uses the color.
    private static string Describe(Vector4 tint)
    {
        string use = tint.W switch
        {
            1.0f => "replaces",
            0.0f => "multiplies",
            -1.0f => "multiplies the luminance",
            _ => tint.W.ToString(CultureInfo.InvariantCulture)
        };

        return string.Create(CultureInfo.InvariantCulture, $"{use} {tint.X:0.####} {tint.Y:0.####} {tint.Z:0.####}");
    }

    private static int IconBytes(TRVersion.Game engine, bool castsShadows)
    {
        Level level = NewLevel(engine);

        AddToCenter(level, new LightInstance(LightType.Point) { CastDynamicShadows = castsShadows });

        return Drawn(level, EditorMode.Lighting, false).Written("ServiceSpriteVertices").Length;
    }

    // The coordinates of a texture that is not in the atlas are the ones of its white pixel.
    private static bool IsInAtlas(Level level, Texture texture)
    {
        using var atlas = new TextureAtlas(new RecordingDevice(), level);

        Vector2 Map(Texture? mapped)
            => atlas.MapFace(mapped, Vector2.Zero, new Vector2(16.0f)).Map(Vector2.One);

        return Map(texture) != Map(null);
    }

    // The pattern of a face out of bounds lies on the face in its own way, so a mirrored texture looks the same.
    private static bool IsOutOfBounds(TRVersion.Game engine, int width)
        => Face(engine, 0.0f, width).SequenceEqual(Face(engine, width, 0.0f));

    private static byte[] Face(TRVersion.Game engine, float left, float right)
    {
        Level level = NewLevel(engine);
        Room room = level.Rooms[0];

        room.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, new TextureArea
        {
            Texture = new WadTexture(Picture(1100)),
            TexCoord0 = new Vector2(left, 0.0f),
            TexCoord1 = new Vector2(right, 0.0f),
            TexCoord2 = new Vector2(right, 16.0f),
            TexCoord3 = new Vector2(left, 16.0f)
        });
        room.BuildGeometry();

        return Drawn(level, EditorMode.FaceEdit, false).Written("Room:" + room.Name).ToArray();
    }

    private static RecordingDevice Drawn(Level level, EditorMode mode, bool realTint)
    {
        var device = new RecordingDevice();
        Room room = level.Rooms[0];
        Vector3 target = room.WorldPos + room.GetLocalCenter();
        var camera = new ArcBallCamera(target, 0.0f, 0.0f, -1.57f, 1.57f, 4096.0f, 10.0f, 100000.0f, 1.0f);

        var scene = new RenderScene(level, camera, new System.Drawing.Size(64, 64), camera.GetViewProjectionMatrix(64.0f, 64.0f), room, default, default, default,
            new SectorColoringInfo(new ColorScheme()), false, false, false, false, true, true, true, true, true, false, true, mode, 10.0f, showVolumes: true, showRealTintForObjects: realTint);

        using var renderer = new LevelRenderer(device, new WadSceneGeometry());

        renderer.RenderFrame(device, scene, [room]);

        return device;
    }

    private static Level NewLevel(TRVersion.Game engine, Wad2? wad = null)
    {
        var level = Level.CreateSimpleLevel(engine);

        level.Rooms[0].Properties.AmbientLight = s_ambientLight;

        if (wad is not null)
        {
            wad.GameVersion = engine.Native();
            level.Settings.Wads.Add(InMemoryWad.Create(wad));
        }

        level.Rooms[0].BuildGeometry();

        return level;
    }

    // Every slot has a triangle as far away as its number, so a hit tells the slot.
    private static Level WithEverySlot(TRVersion.Game engine)
    {
        var moveables = new WadMoveable[SlotCount];

        for (uint slot = 0; slot < SlotCount; slot++)
        {
            moveables[slot] = new WadMoveable(new WadMoveableId(slot));
            moveables[slot].Bones.Add(new WadBone { Mesh = MeshAt(slot, ImageC.Red) });
        }

        return NewLevel(engine, Wad(moveables));
    }

    private static Wad2 Wad(params WadMoveable[] moveables)
    {
        var wad = new Wad2();

        foreach (WadMoveable moveable in moveables)
            wad.Moveables.Add(moveable.Id, moveable);

        return wad;
    }

    private static WadMesh MeshAt(float depth, ImageC image)
    {
        var mesh = new WadMesh();

        mesh.VertexPositions.AddRange([new(-400.0f, -400.0f, depth), new(400.0f, -400.0f, depth), new(0.0f, 400.0f, depth)]);
        mesh.Polys.Add(new WadPolygon
        {
            Shape = WadPolygonShape.Triangle,
            Index1 = 1,
            Index2 = 2,
            Texture = new TextureArea
            {
                DoubleSided = true,
                Texture = new WadTexture(image),
                TexCoord1 = new Vector2(image.Width, 0.0f),
                TexCoord2 = new Vector2(0.0f, image.Height)
            }
        });

        return mesh;
    }

    private static ImageC Picture(int side)
        => ImageC.CreateNew(side, side);

    private static ImportedGeometry ImportTriangle(Level level)
    {
        var geometry = new ImportedGeometry();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();

        try
        {
            ImportedGeometryInfo info = ImportedGeometryInfo.Default;

            info.Path = Path.Combine(directory.FullName, "triangle.mqo");
            Picture(1).SaveToFile(Path.Combine(directory.FullName, "triangle.png"));
            File.WriteAllText(info.Path, """
                Metasequoia Document
                Format Text Ver 1.0
                Material 1 {
                    "Triangle" col(1 1 1 1) tex("triangle.png")
                }
                Object "Triangle" {
                    vertex 3 {
                        -200 -200 0
                        200 -200 0
                        0 200 0
                    }
                    face 1 {
                        3 V(0 1 2) M(0) UV(0 0 1 0 0 1)
                    }
                }
                Eof
                """);
            geometry.Update(level.Settings, [], info);
        }
        finally
        {
            directory.Delete(true);
        }

        Assert.IsNull(geometry.LoadException, geometry.LoadException?.ToString());
        level.Settings.ImportedGeometries.Add(geometry);

        return geometry;
    }
}
