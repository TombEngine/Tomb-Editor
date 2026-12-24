using System.IO;
using System.Numerics;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Util;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

// Scenes of one subject each, packed for several engines and with several settings. The files that a scene needs are written into a folder of their own.
public partial class TexturePackingGoldenTests
{
    private const int TileSize = 64;

    private static readonly TRVersion.Game[] s_engines =
    [
        TRVersion.Game.TR1, TRVersion.Game.TR1X, TRVersion.Game.TR2, TRVersion.Game.TR2X, TRVersion.Game.TR3, TRVersion.Game.TR3X, TRVersion.Game.TR4, TRVersion.Game.TRNG, TRVersion.Game.TR5,
        TRVersion.Game.TombEngine
    ];

    private static readonly PackingScene[] s_packingScenes =
    [
        new("Animations", AddAnimations,
        [
            new(TRVersion.Game.TR2), new(TRVersion.Game.TR4), new(TRVersion.Game.TR4, Reversed: true), new(TRVersion.Game.TR4, FastMode: true), new(TRVersion.Game.TRNG), new(TRVersion.Game.TombEngine),
            new(TRVersion.Game.TombEngine, Reversed: true), new(TRVersion.Game.TombEngine, FastMode: true)
        ], IsLarge: true),
        new("ScrollingAnimations", AddScrollingAnimations,
        [
            new(TRVersion.Game.TR3), new(TRVersion.Game.TR4), new(TRVersion.Game.TR4, Reversed: true), new(TRVersion.Game.TR4, Padding: 0), new(TRVersion.Game.TRNG), new(TRVersion.Game.TRNG, Reversed: true),
            new(TRVersion.Game.TR5), new(TRVersion.Game.TombEngine), new(TRVersion.Game.TombEngine, Reversed: true)
        ], HasDrawnPages: true),
        new("SamePictures", AddSamePictures,
        [
            new(TRVersion.Game.TR3), new(TRVersion.Game.TR4), new(TRVersion.Game.TR4, Reversed: true), new(TRVersion.Game.TR4, RemapsAnimatedTextures: false), new(TRVersion.Game.TR4, FastMode: true),
            new(TRVersion.Game.TR4, Aggressive: true), new(TRVersion.Game.TombEngine), new(TRVersion.Game.TombEngine, Reversed: true), new(TRVersion.Game.TombEngine, FastMode: true)
        ]),
        new("EngineAttributes", AddEngineAttributes, [.. s_engines.Select(static engine => new Variant(engine)), new(TRVersion.Game.TR4, Padding: 0), new(TRVersion.Game.TR3, Padding: 0)]),
        new("MaterialMaps", AddMaterialMaps, [new(TRVersion.Game.TombEngine), new(TRVersion.Game.TombEngine, Padding: 0)]),
        new("Watersheds", AddWatersheds,
        [
            new(TRVersion.Game.TR3), new(TRVersion.Game.TR4), new(TRVersion.Game.TR4, Reversed: true), new(TRVersion.Game.TR4, Aggressive: true), new(TRVersion.Game.TR4, Padding: 0),
            new(TRVersion.Game.TR5, Padding: 32)
        ]),
        new("WadAnimations", AddWadAnimations, [new(TRVersion.Game.TR4), new(TRVersion.Game.TombEngine), new(TRVersion.Game.TombEngine, FastMode: true)]),
        new("ManyFaces", AddManyFaces,
        [
            .. s_engines.Select(static engine => new Variant(engine)), new(TRVersion.Game.TR4, Reversed: true), new(TRVersion.Game.TR4, Aggressive: true, FastMode: true),
            new(TRVersion.Game.TombEngine, Reversed: true)
        ], IsLarge: true),
        new("LaterFaces", AddLaterFaces, [new(TRVersion.Game.TR4), new(TRVersion.Game.TR4, Reversed: true), new(TRVersion.Game.TombEngine), new(TRVersion.Game.TombEngine, Reversed: true)])
    ];

    public static IEnumerable<object[]> PackingScenes
        => s_packingScenes.Select(static scene => new object[] { scene.Name });

    [TestMethod]
    [DynamicData(nameof(PackingScenes), DynamicDataSourceType.Property)]
    public void ThePackingOfTheSceneIsWhatTheGoldenSays(string sceneName)
    {
        PackingScene scene = s_packingScenes.Single(candidate => candidate.Name == sceneName);
        var text = new StringBuilder();

        foreach (Variant variant in scene.Variants)
        {
            string folder = Directory.CreateTempSubdirectory("te-packing-").FullName;

            try
            {
                text.AppendLine("== " + variant.Title + " ==");
                text.AppendLine(Invariant.InInvariantCulture(() => Describe(scene, variant, folder)).Replace(folder, "<folder>").Replace("<folder>\\", "<folder>/"));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        Golden.Verify(s_goldenFolder, sceneName + ".packing", text.ToString());
    }

    [TestMethod]
    public void TheTextureInfosPointBehindTheSpritePagesAsTheGoldenSays()
    {
        var level = new Level();
        level.Settings.GameVersion = TRVersion.Game.TR4;

        Scene scene = new(level, []);
        var texture = new MemoryTexture(level.Settings, "first.png", TexturePictures.ColoredTiles(256, 256, TileSize, seed: 91));
        texture.ResizeBumpMappingInfos(4, 4);
        texture.SetBumpMappingLevel(1, 0, BumpMappingLevel.Level2);

        scene.Faces.Add(new("room", Tile(texture, 0, 0)));
        scene.Faces.Add(new("room with a bump map", Tile(texture, 1, 0)));
        scene.Faces.Add(new("moveable", Scene.Quad(WadFixture.GradientTexture(64, 64, 3), 0, 0, 64, 64), Target.Moveable));

        var manager = new TexInfoManager(level, new CollectingProgressReporter(), 256);
        var text = new StringBuilder();

        foreach (Face face in scene.Faces)
            manager.AddTexture(face.Area, face.Target == Target.Room, face.Triangle, face.Topmost);

        manager.LayOutAllData(level.Settings.GameVersion);
        manager.UpdateTiles(3);

        text.AppendLine("pages: rooms " + Invariant.I(manager.NumRoomPages) + " objects " + Invariant.I(manager.NumObjectsPages) + " bump " + Invariant.I(manager.NumBumpPages));
        WriteHex(text, "object textures as written", CompilerStateText.Written(writer => manager.WriteTextureInfos(writer, level)));

        Golden.Verify(s_goldenFolder, "SpritePages.packing", text.ToString());
    }

    private static string Describe(PackingScene packingScene, Variant variant, string folder)
    {
        var level = new Level();
        level.Settings.GameVersion = variant.Version;
        level.Settings.LevelFilePath = Path.Combine(folder, "level.prj2");
        level.Settings.TexturePadding = variant.Padding;
        level.Settings.FastMode = variant.FastMode;
        level.Settings.AgressiveTexturePacking = variant.Aggressive;
        level.Settings.RemapAnimatedTextures = variant.RemapsAnimatedTextures;

        var scene = new Scene(level, []);
        packingScene.AddTo(scene, folder);

        if (variant.Reversed)
            scene.Faces.Reverse();

        if (variant.Version == TRVersion.Game.TombEngine)
            return packingScene.IsLarge ? Shortened(DescribeTombEngine(scene)) : DescribeTombEngine(scene);

        (string portable, string pages) = DescribeClassic(scene);
        string text = packingScene.IsLarge ? Shortened(portable) : portable;

        // The platform draws the pages of the scrolling textures, so only their size is the same everywhere.
        return text + (packingScene.HasDrawnPages ? string.Join("\n", pages.Split('\n').Select(static line => line.Split(" fnv=")[0])) : pages);
    }

    // Puts eight entries into a line, and only the checksum of each group of lines that is not about the faces.
    private static string Shortened(string description)
    {
        var text = new StringBuilder();
        string title = string.Empty;
        List<string> entries = [];

        foreach (string line in description.Split('\n').Select(static line => line.TrimEnd('\r')))
        {
            if (line.StartsWith("  ", StringComparison.Ordinal))
            {
                entries.Add(line.Trim());
                continue;
            }

            Flush();
            title = line;
        }

        Flush();

        return text.ToString();

        void Flush()
        {
            if (title == "faces:")
            {
                text.AppendLine(title);

                foreach (string[] row in entries.Chunk(8))
                    text.AppendLine("  " + string.Join(", ", row.Select(static entry => entry.Replace(" -> ", " ").Replace(" turned ", "/"))));
            }
            else if (title.Length > 0)
            {
                text.AppendLine(title + (entries.Count > 0 ? ", lines " + TextChecksum.OfLines(entries) : string.Empty));
            }

            entries.Clear();
        }
    }

    // Sets that change frames, and faces that show them in every shape: turned, mirrored, as each of the four triangles, additive, moved a little, and in parts.
    private static void AddAnimations(Scene scene, string folder)
    {
        var first = new MemoryTexture(scene.Level.Settings, "first.png", TexturePictures.ColoredTiles(256, 256, TileSize, seed: 11));
        var second = new MemoryTexture(scene.Level.Settings, "second.png", TexturePictures.ColoredTiles(256, 128, TileSize, seed: 12));

        TextureArea[] water = [Tile(first, 0, 3), Tile(first, 1, 3), Tile(first, 2, 3)];
        TextureArea fan = Tile(first, 0, 2);
        TextureArea[] conveyor = [.. Enumerable.Range(0, 4).Select(index => Scene.Quad(first, 64 + (8 * index), 130, 112 + (8 * index), 178))];
        TextureArea[] door = [Scene.Quad(first, 192, 128, 224, 224), Scene.Quad(first, 224, 128, 256, 224)];
        TextureArea[] twoPictures = [Tile(first, 1, 0), Tile(second, 1, 0)];

        AddSet(scene, "Water", AnimatedTextureAnimationType.Frames, water);
        scene.Level.Settings.AnimatedTextureSets[0].Frames[1].Repeat = 2;
        AddSet(scene, "Fan", AnimatedTextureAnimationType.PFrames, [.. Enumerable.Range(0, 4).Select(steps => Scene.Turned(fan, steps))]);
        AddSet(scene, "Conveyor", AnimatedTextureAnimationType.Frames, conveyor);
        AddSet(scene, "Door", AnimatedTextureAnimationType.Frames, door);
        AddSet(scene, "Two pictures", AnimatedTextureAnimationType.Frames, twoPictures);
        AddSet(scene, "Water again", AnimatedTextureAnimationType.Frames, [water[2], water[0]]);
        AddSet(scene, "Still", AnimatedTextureAnimationType.Frames, [Tile(first, 0, 0)]);

        AddShapes(scene, "water", water[0]);
        scene.Faces.Add(new("second frame of water", water[1]));
        scene.Faces.Add(new("additive water", water[1] with { BlendMode = BlendMode.Additive }));
        scene.Faces.Add(new("water of two sides", water[2] with { DoubleSided = true }));
        scene.Faces.Add(new("moved water", Scene.Moved(water[1], 2.0f)));
        scene.Faces.Add(new("water moved too far", Scene.Moved(water[1], 6.0f)));
        scene.Faces.Add(new("moved half of water", Scene.Moved(water[1], 4.0f), Triangle: true));
        scene.Faces.Add(new("moveable with water", water[0], Target.Moveable));

        for (int steps = 0; steps < 3; steps++)
            scene.Faces.Add(new("fan turned " + Invariant.I(steps), Scene.Turned(fan, steps)));

        scene.Faces.Add(new("mirrored fan", Scene.Mirrored(fan)));
        scene.Faces.Add(new("half of fan", TriangleOf(fan, 2), Triangle: true));
        scene.Faces.Add(new("conveyor", conveyor[2]));
        scene.Faces.Add(new("half of conveyor", TriangleOf(conveyor[0], 3), Triangle: true));
        scene.Faces.Add(new("subtractive conveyor", conveyor[1] with { BlendMode = BlendMode.Subtract }));
        scene.Faces.Add(new("door", door[1]));
        scene.Faces.Add(new("turned door", Scene.Turned(door[0], 3)));
        scene.Faces.Add(new("second picture", twoPictures[1]));
        scene.Faces.Add(new("half of first picture", twoPictures[0], Triangle: true));
        scene.Faces.Add(new("still", Tile(first, 0, 0)));

        foreach ((string name, TextureArea frame) in new[] { ("water", water[1]), ("door", door[0]) })
        {
            Rectangle2 whole = frame.GetRect();
            Vector2 half = whole.Size / 2.0f;

            foreach (Vector2 place in new[] { Vector2.Zero, Vector2.UnitX, Vector2.UnitY, Vector2.One })
            {
                Vector2 start = whole.Start + (place * half);
                TextureArea part = Scene.Grouped(first, new Rectangle2(start, start + half), whole);
                string title = "part " + Invariant.I((int)place.X) + "," + Invariant.I((int)place.Y) + " of " + name;

                scene.Faces.Add(new(title, part));
                scene.Faces.Add(new("turned " + title, Scene.Turned(part, 1)));
                scene.Faces.Add(new("mirrored " + title, Scene.Mirrored(part)));
                scene.Faces.Add(new("half of " + title, part, Triangle: true));
                scene.Faces.Add(new("additive " + title, part with { BlendMode = BlendMode.Additive }));
            }
        }

        scene.Faces.Add(new("same water turned", Scene.Turned(water[2], 3)));
    }

    // Sets that scroll, whose triangles the engines that play them get as quads.
    private static void AddScrollingAnimations(Scene scene, string folder)
    {
        var first = new MemoryTexture(scene.Level.Settings, "first.png", TexturePictures.ColoredTiles(256, 256, TileSize, seed: 11));
        TextureArea fall = Tile(first, 1, 1);
        TextureArea river = Scene.Quad(first, 128, 64, 192, 192);
        TextureArea[] slides = [Tile(first, 0, 3), Tile(first, 1, 3)];

        AddSet(scene, "Water", AnimatedTextureAnimationType.Frames, [Tile(first, 2, 3), Tile(first, 3, 3)]);
        AddSet(scene, "Fall", AnimatedTextureAnimationType.UVRotate, [fall]);
        AddSet(scene, "River", AnimatedTextureAnimationType.RiverRotate, [river]);
        AddSet(scene, "Slide", AnimatedTextureAnimationType.HalfRotate, slides);
        AddSet(scene, "Screen", AnimatedTextureAnimationType.Video, [Tile(first, 3, 0)]);
        scene.Level.Settings.AnimatedTextureSets[1].TenUvRotateDirection = 90.0f;
        scene.Level.Settings.AnimatedTextureSets[1].TenUvRotateSpeed = 0.5f;

        scene.Faces.Add(new("water", Tile(first, 2, 3)));
        scene.Faces.Add(new("additive slide", slides[1] with { BlendMode = BlendMode.Additive }));
        AddShapes(scene, "fall", fall);
        scene.Faces.Add(new("additive fall", fall with { BlendMode = BlendMode.Additive }));
        scene.Faces.Add(new("additive half of fall", TriangleOf(fall, 3) with { BlendMode = BlendMode.Additive }, Triangle: true));
        scene.Faces.Add(new("mirrored river", Scene.Mirrored(river)));
        scene.Faces.Add(new("additive river", river with { BlendMode = BlendMode.Additive }));
        scene.Faces.Add(new("half of river", TriangleOf(river, 1), Triangle: true));
        scene.Faces.Add(new("part of fall", Scene.Grouped(first, new Rectangle2(64.0f, 64.0f, 96.0f, 96.0f), fall.GetRect())));
        scene.Faces.Add(new("topmost fall", fall, Topmost: true));
        scene.Faces.Add(new("screen", Tile(first, 3, 0)));
        scene.Faces.Add(new("moveable with fall", fall, Target.Moveable));
        scene.Faces.Add(new("tile", Tile(first, 0, 0)));
    }

    // Pictures that are in the level more than once: in one texture, in the textures of a wad and in a frame of an animation, as they are, turned, and with other areas around them.
    private static void AddSamePictures(Scene scene, string folder)
    {
        ImageC picture = TexturePictures.ColoredTiles(256, 256, TileSize, seed: 31);

        // The second row starts with copies of tiles of the first one, and the third one holds areas of one color.
        picture.CopyFrom(0, 64, picture, 0, 0, 64, 64);
        picture.CopyFrom(64, 64, picture, 128, 0, 64, 64);
        Fill(picture, new RectangleInt2(0, 128, 192, 192), new ColorC(40, 90, 160));

        var first = new MemoryTexture(scene.Level.Settings, "first.png", picture);
        var second = new MemoryTexture(scene.Level.Settings, "second.png", picture);
        var other = new MemoryTexture(scene.Level.Settings, "other.png", TexturePictures.ColoredTiles(256, 256, TileSize, seed: 32));

        AddSet(scene, "Same", AnimatedTextureAnimationType.Frames, [Tile(first, 0, 3), Tile(other, 0, 3), Tile(first, 1, 3)]);
        AddSet(scene, "Repeated", AnimatedTextureAnimationType.Frames, [Tile(first, 0, 1), Tile(first, 0, 0), Tile(first, 3, 1)]);

        ImageC wadPicture = ImageC.CreateNew(128, 128);
        wadPicture.CopyFrom(0, 0, picture, 0, 0, 128, 64);
        wadPicture.CopyFrom(64, 64, picture, 64, 192, 64, 64);
        wadPicture.CopyFrom(0, 64, picture, 128, 192, 64, 64);
        var sheet = new WadTexture(wadPicture);
        var frame = new WadTexture(CopyOf(picture, 0, 192, 64, 64));
        var otherFrame = new WadTexture(CopyOf(other.Image, 0, 192, 64, 64));
        var tile = new WadTexture(CopyOf(picture, 0, 0, 64, 64));

        scene.Faces.AddRange(
        [
            new("tile", Tile(first, 0, 0)),
            new("copy of the tile", Tile(first, 0, 1)),
            new("half of the copy", Tile(first, 0, 1), Triangle: true),
            new("additive copy", Tile(first, 0, 1, BlendMode.Additive)),
            new("tile of the second file", Tile(second, 0, 0)),
            new("third tile", Tile(first, 2, 0)),
            new("inside of the copy of the third tile", Scene.Quad(first, 80, 80, 112, 112)),
            new("copy of the third tile", Tile(first, 1, 1)),
            new("one color, square", Scene.Quad(first, 0, 128, 32, 160)),
            new("one color, wide", Scene.Quad(first, 64, 128, 128, 144)),
            new("one color, high", Scene.Quad(first, 130, 128, 146, 192)),
            new("one color, another square", Scene.Quad(first, 160, 150, 192, 182)),
            new("frame", Tile(first, 0, 3)),
            new("moveable with the frame", Whole(frame), Target.Moveable),
            new("moveable with the frame, turned", Scene.Turned(Whole(frame), 1), Target.Moveable),
            new("moveable with the frame, mirrored", Scene.Mirrored(Whole(frame)), Target.Moveable),
            new("moveable with half of the frame", TriangleOf(Whole(frame), 2), Target.Moveable, Triangle: true),
            new("additive moveable with the frame", Whole(frame) with { BlendMode = BlendMode.Additive }, Target.Moveable),
            new("static with the frame", Whole(frame), Target.Static),
            new("static with the frame of the other file", Whole(otherFrame), Target.Static),
            new("moveable with a frame in a sheet", Scene.Quad(sheet, 64, 64, 128, 128), Target.Moveable),
            new("moveable with a tile in a sheet", Scene.Quad(sheet, 0, 0, 64, 64), Target.Moveable),
            new("moveable with a part of a sheet", Scene.Quad(sheet, 0, 64, 32, 96), Target.Moveable),
            new("moveable with the tile", Whole(tile), Target.Moveable),
            new("static with the tile", Whole(tile), Target.Static),
            new("moveable with a tile of the level", Tile(first, 0, 0), Target.Moveable),
            new("moveable with an old tile of the level", Tile(first, 3, 2), Target.Moveable)
        ]);
    }

    // Everything of a texture info that the engines store or show differently: blend modes, transparent pixels, bump levels and custom bump maps.
    private static void AddEngineAttributes(Scene scene, string folder)
    {
        LevelSettings settings = scene.Level.Settings;
        ImageC picture = TexturePictures.ColoredTiles(256, 256, TileSize, seed: 41);
        Fill(picture, new RectangleInt2(80, 16, 96, 32), new ColorC(0, 0, 0, 0));
        Fill(picture, new RectangleInt2(144, 16, 160, 32), new ColorC(200, 100, 50, 128));

        var first = new MemoryTexture(settings, "first.png", picture);
        first.ResizeBumpMappingInfos(4, 4);
        first.SetBumpMappingLevel(0, 1, BumpMappingLevel.Level1);
        first.SetBumpMappingLevel(1, 1, BumpMappingLevel.Level2);
        first.SetBumpMappingLevel(2, 1, BumpMappingLevel.Level3);

        foreach (BlendMode mode in Enum.GetValues<BlendMode>())
        {
            scene.Faces.Add(new("tile " + mode, Tile(first, 0, 0, mode)));
            scene.Faces.Add(new("moveable " + mode, Scene.Quad(first, 192, 192, 256, 256, mode), Target.Moveable));
        }

        scene.Faces.Add(new("tile with a hole", Tile(first, 1, 0)));
        scene.Faces.Add(new("additive tile with a hole", Tile(first, 1, 0, BlendMode.Additive)));
        scene.Faces.Add(new("whole part of the tile with a hole", Scene.Quad(first, 96, 32, 128, 64)));
        scene.Faces.Add(new("half transparent tile", Tile(first, 2, 0)));
        scene.Faces.Add(new("moveable with a half transparent tile", Tile(first, 2, 0), Target.Moveable));

        foreach (int column in new[] { 0, 1, 2 })
        {
            scene.Faces.Add(new("tile with bump level " + Invariant.I(column + 1), Tile(first, column, 1)));
            scene.Faces.Add(new("half with bump level " + Invariant.I(column + 1), Tile(first, column, 1), Triangle: true));
            scene.Faces.Add(new("moveable with bump level " + Invariant.I(column + 1), Tile(first, column, 1), Target.Moveable));
        }

        AddSet(scene, "Bumped", AnimatedTextureAnimationType.Frames, [Tile(first, 0, 3), Tile(first, 1, 3)]);
        first.SetBumpMappingLevel(1, 3, BumpMappingLevel.Level2);
        scene.Faces.Add(new("animation with a bumped frame", Tile(first, 0, 3)));

        for (int corner = 0; corner < 4; corner++)
        {
            TextureArea tile = Scene.Turned(Tile(first, 3, corner % 2), corner);

            scene.Faces.Add(new("triangle " + Invariant.I(corner), tile, Triangle: true));
            scene.Faces.Add(new("mirrored triangle " + Invariant.I(corner), Mirrored(tile), Triangle: true));
        }

        scene.Faces.Add(new("mirrored quad", Scene.Mirrored(Tile(first, 3, 2))));
        scene.Faces.Add(new("tile of a full page", Scene.Quad(first, 0, 0, 256, 256)));

        ImageC bump = TexturePictures.Patterned(128, 128, 32);
        bump.SaveToFile(Path.Combine(folder, "bump.png"));
        CopyOf(bump, 0, 0, 64, 64).SaveToFile(Path.Combine(folder, "small.png"));

        foreach ((string name, int seed) in new[] { ("bump", 42), ("small", 43), ("missing", 44) })
        {
            var texture = new MemoryTexture(settings, name + "ed.png", TexturePictures.ColoredTiles(128, 128, TileSize, seed)) { BumpPath = Path.Combine(folder, name + ".png") };
            texture.ResizeBumpMappingInfos(2, 2);
            texture.SetBumpMappingLevel(1, 1, BumpMappingLevel.Level3);

            scene.Faces.Add(new("custom bump map " + name, Tile(texture, 0, 0)));
            scene.Faces.Add(new("custom bump map " + name + " again", Tile(texture, 1, 1)));
        }
    }

    // Faces that find an area which is there already, but need more of it: the whole area of a group texturing tool around it, or its place at the top of a page.
    private static void AddLaterFaces(Scene scene, string folder)
    {
        var first = new MemoryTexture(scene.Level.Settings, "first.png", TexturePictures.ColoredTiles(256, 256, TileSize, seed: 81));
        var group = new Rectangle2(64.0f, 64.0f, 192.0f, 192.0f);

        scene.Faces.Add(new("alone", Scene.Quad(first, 80, 80, 112, 112)));
        scene.Faces.Add(new("alone at the side", Scene.Quad(first, 0, 200, 40, 240)));
        scene.Faces.Add(new("same area in a group", Scene.Grouped(first, new Rectangle2(80.0f, 80.0f, 112.0f, 112.0f), group)));
        scene.Faces.Add(new("other area in the group", Scene.Quad(first, 140, 140, 180, 180)));

        ImageC picture = TexturePictures.ColoredTiles(64, 64, TileSize / 2, seed: 82);
        var large = new WadTexture(TexturePictures.ColoredTiles(128, 128, TileSize, seed: 83));
        var texture = new WadTexture(picture);
        var sameTexture = new WadTexture(TexturePictures.ColoredTiles(128, 64, TileSize / 2, seed: 84));
        sameTexture.Image.CopyFrom(64, 0, picture, 0, 0, 64, 64);

        scene.Faces.Add(new("large moveable", Scene.Quad(large, 0, 0, 128, 128), Target.Moveable));
        scene.Faces.Add(new("moveable", Scene.Quad(texture, 0, 0, 64, 64), Target.Moveable));
        scene.Faces.Add(new("same picture on top", Scene.Quad(sameTexture, 64, 0, 128, 64), Target.Moveable, Topmost: true));
    }

    // Textures with the maps of a material beside them, as files that follow the names or that a material names.
    private static void AddMaterialMaps(Scene scene, string folder)
    {
        LevelSettings settings = scene.Level.Settings;
        string[] suffixes = ["N", "H", "S", "AO", "R", "E"];

        var full = Textured("full", 51);
        var part = Textured("part", 52);
        var plain = Textured("plain", 53);
        var reflective = Textured("reflective", 54);
        var broken = Textured("broken", 55);

        foreach (string suffix in suffixes)
            SaveMap("full_" + suffix + ".png", 128, 60 + suffix.Length + suffix[0]);

        SaveMap("part_R.png", 128, 70);
        SaveMap("broken_N.png", 64, 71);
        SaveMap("broken_E.png", 128, 72);
        File.WriteAllText(Path.Combine(folder, "broken_S.png"), "no picture");
        SaveMap("glow.png", 128, 73);
        File.WriteAllText(Path.Combine(folder, "reflective.xml"),
            "<?xml version=\"1.0\"?><MaterialData><Type>1</Type><Name>Mirror</Name><EmissiveMap>glow.png</EmissiveMap><HeightMap>gone.png</HeightMap></MaterialData>");

        part.SetBumpMappingLevel(1, 0, BumpMappingLevel.Level2);
        AddSet(scene, "Water", AnimatedTextureAnimationType.Frames, [Tile(full, 0, 1), Tile(full, 1, 1)]);
        AddSet(scene, "Fall", AnimatedTextureAnimationType.UVRotate, [Tile(part, 0, 1)]);

        foreach (MemoryTexture texture in new[] { plain, full, part, reflective, broken })
        {
            scene.Faces.Add(new("tile of " + texture.Path, Tile(texture, 0, 0)));
            scene.Faces.Add(new("second tile of " + texture.Path, Scene.Quad(texture, 64, 0, 128, 48)));
            scene.Faces.Add(new("animated tile of " + texture.Path, Tile(texture, 0, 1)));
        }

        // Only the texture of a wad that names a file has maps.
        var embedded = new WadTexture(CopyOf(full.Image, 0, 0, 128, 128));
        ImageC external = TexturePictures.ColoredTiles(128, 128, TileSize, seed: 56);
        var named = new WadTexture(external) { AbsolutePath = Path.Combine(folder, "full.png") };

        scene.Faces.Add(new("static without a file", Tile(embedded, 0, 0), Target.Static));
        scene.Faces.Add(new("static with a file", Tile(named, 1, 0), Target.Static));
        scene.Faces.Add(new("moveable with a file", Tile(named, 1, 1), Target.Moveable));

        MemoryTexture Textured(string name, int seed)
        {
            var texture = new MemoryTexture(settings, Path.Combine(folder, name + ".png"), TexturePictures.ColoredTiles(128, 128, TileSize, seed));
            texture.ResizeBumpMappingInfos(2, 2);

            return texture;
        }

        void SaveMap(string name, int size, int seed)
            => TexturePictures.ColoredTiles(size, size, TileSize / 2, seed).SaveToFile(Path.Combine(folder, name));
    }

    // Waterfalls, whose first face keeps the top of the page and has no border above it, and the same pictures on other faces.
    private static void AddWatersheds(Scene scene, string folder)
    {
        var first = new MemoryTexture(scene.Level.Settings, "first.png", TexturePictures.ColoredTiles(256, 256, TileSize, seed: 61));
        WadTexture low = WadFixture.GradientTexture(64, 64, 1);
        WadTexture high = WadFixture.GradientTexture(64, 256, 2);
        WadTexture wide = WadFixture.GradientTexture(256, 240, 3);
        WadTexture shared = WadFixture.GradientTexture(64, 128, 4);

        // Another texture with the pixels of a part of the first one.
        var copy = new WadTexture(CopyOf(shared.Image, 0, 64, 64, 64));

        scene.Faces.AddRange(
        [
            new("large picture", Whole(WadFixture.GradientTexture(128, 128, 5)), Target.Moveable),
            new("low watershed", Whole(low), Target.Moveable, Topmost: true),
            new("low watershed again", Whole(low), Target.Moveable),
            new("high watershed", Whole(high), Target.Moveable, Topmost: true),
            new("wide watershed", Whole(wide), Target.Moveable, Topmost: true),
            new("half of a shared picture", Scene.Quad(shared, 0, 0, 64, 64), Target.Moveable),
            new("lower half of the shared picture", Scene.Quad(shared, 0, 64, 64, 128), Target.Moveable),
            new("copy of the lower half as a watershed", Whole(copy), Target.Moveable, Topmost: true),
            new("whole shared picture", Whole(shared), Target.Moveable),
            new("half of the low watershed", Whole(low), Target.Moveable, Triangle: true, Topmost: true),
            new("small picture", Whole(WadFixture.CheckerTexture(16, 16)), Target.Moveable),
            new("tile", Tile(first, 0, 0)),
            new("large tile", Scene.Quad(first, 64, 0, 192, 128)),
            new("watershed of a room", Tile(first, 3, 0), Topmost: true),
            new("wide tile", Scene.Quad(first, 0, 130, 250, 250), Topmost: true),
            new("tile that becomes a watershed", Tile(first, 0, 1)),
            new("the watershed of the tile", Tile(first, 0, 1), Topmost: true),
            new("tile around the watershed", Scene.Quad(first, 0, 0, 64, 128))
        ]);
    }

    // The animated textures of a wad, which moveables and static meshes of Tomb Engine show.
    private static void AddWadAnimations(Scene scene, string folder)
    {
        var first = new MemoryTexture(scene.Level.Settings, "first.png", TexturePictures.ColoredTiles(256, 256, TileSize, seed: 81));
        var forMoveables = new WadTexture(TexturePictures.ColoredTiles(128, 128, TileSize, seed: 82));
        var forStatics = new WadTexture(TexturePictures.ColoredTiles(128, 128, TileSize, seed: 83));
        var forBoth = new WadTexture(TexturePictures.ColoredTiles(128, 128, TileSize, seed: 84));

        // Its frames show one picture twice.
        ImageC repeated = TexturePictures.ColoredTiles(128, 128, TileSize, seed: 85);
        repeated.CopyFrom(64, 0, repeated, 0, 0, 64, 64);
        var withCopies = new WadTexture(repeated);

        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        WadMoveable moveable = WadFixture.SimpleMoveable(1, forMoveables, forBoth);
        WadMoveable second = WadFixture.SimpleMoveable(2, withCopies, withCopies);
        wad.Moveables.Add(moveable.Id, moveable);
        wad.Moveables.Add(second.Id, second);
        uint id = 1;

        foreach (WadTexture texture in new[] { forStatics, forBoth })
        {
            WadStatic mesh = WadFixture.Static(id++, texture, WadMeshLightingType.Normals);
            wad.Statics.Add(mesh.Id, mesh);
        }

        foreach ((string name, WadTexture texture) in new[] { ("Moveables", forMoveables), ("Statics", forStatics), ("Both", forBoth), ("Copies", withCopies) })
            wad.AnimatedTextureSets.Add(SetOf(name, AnimatedTextureAnimationType.Frames, [Tile(texture, 0, 0), Tile(texture, 1, 0), Tile(texture, 0, 1)]));

        wad.AnimatedTextureSets.Add(SetOf("Scrolling", AnimatedTextureAnimationType.UVRotate, [Tile(forBoth, 1, 1)]));
        scene.Level.Settings.Wads.Add(InMemoryWad.Create(wad));
        AddSet(scene, "Level", AnimatedTextureAnimationType.Frames, [Tile(first, 0, 0), Tile(first, 1, 0)]);

        scene.Faces.Add(new("room", Tile(first, 1, 0)));

        foreach ((string name, WadTexture texture) in new[] { ("first", forMoveables), ("second", forStatics), ("third", forBoth), ("fourth", withCopies) })
        {
            foreach (Target target in new[] { Target.Moveable, Target.Static })
            {
                scene.Faces.Add(new(target + " with the " + name + " texture", Tile(texture, 0, 0), target));
                scene.Faces.Add(new(target + " with half of the " + name + " texture", Scene.Turned(Tile(texture, 0, 1), 1), target, Triangle: true));
                scene.Faces.Add(new(target + " with the rest of the " + name + " texture", Tile(texture, 1, 1), target));
                scene.Faces.Add(new(target + " with the " + name + " texture, screen", Tile(texture, 1, 0, BlendMode.Screen), target));
            }
        }
    }

    // Many faces of all kinds, chosen at random but always the same, so that lookups, merges and pages meet in ways that the other scenes do not spell out.
    private static void AddManyFaces(Scene scene, string folder)
    {
        const int Count = 900;
        var random = new Random(5);
        LevelSettings settings = scene.Level.Settings;

        Texture[] roomTextures =
        [
            new MemoryTexture(settings, "first.png", TexturePictures.ColoredTiles(256, 512, TileSize, seed: 71)),
            new MemoryTexture(settings, "second.png", TexturePictures.Patterned(256, 256, TileSize)),
            new MemoryTexture(settings, "third.png", TexturePictures.ColoredTiles(512, 256, TileSize / 2, seed: 72))
        ];

        ((MemoryTexture)roomTextures[2]).ResizeBumpMappingInfos(8, 4);
        ((MemoryTexture)roomTextures[2]).SetBumpMappingLevel(2, 2, BumpMappingLevel.Level2);
        Fill(roomTextures[0].Image, new RectangleInt2(70, 70, 80, 80), new ColorC(0, 0, 0, 0));

        Texture[] objectTextures =
        [
            new WadTexture(CopyOf(roomTextures[0].Image, 0, 128, 128, 128)), WadFixture.CheckerTexture(64, 64), WadFixture.GradientTexture(128, 256, 6),
            new WadTexture(CopyOf(roomTextures[1].Image, 0, 0, 192, 192))
        ];

        AddSet(scene, "First", AnimatedTextureAnimationType.Frames, [Tile(roomTextures[0], 0, 2), Tile(roomTextures[0], 1, 2), Tile(roomTextures[0], 2, 2)]);
        AddSet(scene, "Second", AnimatedTextureAnimationType.PFrames, [Tile(roomTextures[1], 0, 0), Tile(roomTextures[1], 2, 1)]);
        AddSet(scene, "Third", AnimatedTextureAnimationType.Frames, [.. Enumerable.Range(0, 6).Select(index => Scene.Quad(roomTextures[2], 20 * index, 64, (20 * index) + 60, 124))]);

        BlendMode[] blendModes = [BlendMode.Normal, BlendMode.Normal, BlendMode.Normal, BlendMode.Additive, BlendMode.AlphaTest, BlendMode.Screen];

        for (int i = 0; i < Count; i++)
        {
            Target target = random.Next(3) == 0 ? (Target)random.Next(1, 3) : Target.Room;
            Texture[] textures = target == Target.Room ? roomTextures : objectTextures;
            Texture texture = textures[random.Next(textures.Length)];
            TextureArea area = PickArea(random, texture);
            bool triangle = random.Next(3) == 0;

            area.BlendMode = blendModes[random.Next(blendModes.Length)];
            area.DoubleSided = random.Next(8) == 0;
            area = Scene.Turned(area, random.Next(4));

            if (random.Next(3) == 0)
                area = triangle ? Mirrored(area) : Scene.Mirrored(area);

            scene.Faces.Add(new(Invariant.I(i), area, target, triangle, Topmost: random.Next(40) == 0));
        }
    }

    // A tile, a group of cells, a cell of a group or any area on the grid or between its lines.
    private static TextureArea PickArea(Random random, Texture texture)
    {
        int columns = texture.Image.Width / TileSize;
        int rows = texture.Image.Height / TileSize;
        int column = random.Next(columns);
        int row = random.Next(rows);

        switch (random.Next(5))
        {
            case 0:
            case 1:
                return Tile(texture, column, row);

            case 2:
                int right = Math.Min(columns, column + random.Next(1, 4));
                int bottom = Math.Min(rows, row + random.Next(1, 4));

                return Scene.Quad(texture, column * TileSize, row * TileSize, right * TileSize, bottom * TileSize);

            case 3:
                var tile = new Rectangle2(column * TileSize, row * TileSize, (column + 1) * TileSize, (row + 1) * TileSize);
                int parts = random.Next(2, 5);
                Vector2 size = tile.Size / parts;
                Vector2 start = tile.Start + (new Vector2(random.Next(parts), random.Next(parts)) * size);

                return Scene.Grouped(texture, new Rectangle2(start, start + size), tile);

            default:
                float left = random.Next(texture.Image.Width - 40) + (random.Next(4) * 0.25f);
                float top = random.Next(texture.Image.Height - 40) + (random.Next(4) * 0.25f);

                return Scene.Quad(texture, left, top, left + random.Next(8, 39), top + random.Next(8, 39));
        }
    }

    // The quad at each turn and its four triangles at each turn, and all of them mirrored.
    private static void AddShapes(Scene scene, string name, TextureArea quad)
    {
        foreach (bool mirrored in new[] { false, true })
        {
            string title = (mirrored ? "mirrored " : string.Empty) + name;

            for (int steps = 0; steps < 4; steps++)
                scene.Faces.Add(new(title + " turned " + Invariant.I(steps), Scene.Turned(mirrored ? Scene.Mirrored(quad) : quad, steps)));

            for (int corner = 0; corner < 4; corner++)
            {
                for (int steps = 0; steps < 3; steps++)
                {
                    TextureArea triangle = TriangleOf(quad, corner);
                    triangle.Rotate(steps, isTriangle: true);

                    scene.Faces.Add(new(title + " without corner " + Invariant.I(corner) + " turned " + Invariant.I(steps), mirrored ? Mirrored(triangle) : triangle, Triangle: true));
                }
            }
        }
    }

    private static TextureArea TriangleOf(TextureArea quad, int leftOutCorner)
    {
        TextureArea turned = Scene.Turned(quad, leftOutCorner + 1);
        turned.TexCoord3 = turned.TexCoord2;

        return turned;
    }

    private static TextureArea Mirrored(TextureArea triangle)
    {
        triangle.Mirror(isTriangle: true);

        return triangle;
    }

    private static TextureArea Tile(Texture texture, int column, int row, BlendMode blendMode = BlendMode.Normal)
        => Scene.Quad(texture, column * TileSize, row * TileSize, (column + 1) * TileSize, (row + 1) * TileSize, blendMode);

    private static TextureArea Whole(Texture texture)
        => Scene.Quad(texture, 0, 0, texture.Image.Width, texture.Image.Height);

    private static void AddSet(Scene scene, string name, AnimatedTextureAnimationType type, IReadOnlyList<TextureArea> frames)
        => scene.Level.Settings.AnimatedTextureSets.Add(SetOf(name, type, frames));

    private static AnimatedTextureSet SetOf(string name, AnimatedTextureAnimationType type, IReadOnlyList<TextureArea> frames) => new()
    {
        Name = name,
        AnimationType = type,
        Fps = 6.0f,
        Frames =
        [
            .. frames.Select(static frame => new AnimatedTextureFrame
            {
                Texture = frame.Texture,
                TexCoord0 = frame.TexCoord0,
                TexCoord1 = frame.TexCoord1,
                TexCoord2 = frame.TexCoord2,
                TexCoord3 = frame.TexCoord3
            })
        ]
    };

    private static ImageC CopyOf(ImageC picture, int x, int y, int width, int height)
    {
        ImageC copy = ImageC.CreateNew(width, height);
        copy.CopyFrom(0, 0, picture, x, y, width, height);

        return copy;
    }

    private static void Fill(ImageC picture, RectangleInt2 area, ColorC color)
    {
        for (int y = area.Y0; y < area.Y1; y++)
        {
            for (int x = area.X0; x < area.X1; x++)
                picture.SetPixel(x, y, color);
        }
    }

    /// <summary>A set of faces that is packed in several ways.</summary>
    /// <param name="Name">The name of the golden.</param>
    /// <param name="AddTo">Adds the settings and the faces to an empty scene; it can write files into the folder.</param>
    /// <param name="Variants">The engines and settings.</param>
    /// <param name="HasDrawnPages">Whether the pages of the classic engines hold pictures that the platform draws, so that only their size is compared.</param>
    /// <param name="IsLarge">Whether the golden holds checksums where the others hold the whole data.</param>
    private sealed record PackingScene(string Name, Action<Scene, string> AddTo, IReadOnlyList<Variant> Variants, bool HasDrawnPages = false, bool IsLarge = false);

    private sealed record Variant(TRVersion.Game Version, int Padding = 8, bool FastMode = false, bool Aggressive = false, bool RemapsAnimatedTextures = true, bool Reversed = false)
    {
        public string Title
            => string.Join(", ", new[]
            {
                Version.ToString(), "padding " + Invariant.I(Padding), FastMode ? "fast mode" : string.Empty, Aggressive ? "aggressive" : string.Empty,
                RemapsAnimatedTextures ? string.Empty : "without remapping", Reversed ? "in the other order" : string.Empty
            }.Where(static part => part.Length > 0));
    }
}
