using System.Buffers.Binary;
using System.Collections;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData;

// What the compilers make of textures and sounds, what their files hold, and where they say that a limit is passed.
public partial class EngineRulesGoldenTests
{
    private const int HighSoundId = 600;
    private const int ManyRooms = 258;

    private static readonly BlendMode[] s_blendModes = Enum.GetValues<BlendMode>();

    private static void AskAboutTextures(EngineTable table)
    {
        var textures = new ProbeLevel(static builder =>
        {
            foreach (string name in s_blendModes.Select(static mode => mode.ToString()).Concat(["double sided", "one sided", "bump map"]))
                AddApart(builder, name);

            AddApart(builder, "scrolling").FloorCorners(1, 1, Click, 0, 0, 0);
            AddApart(builder, "imported").Add(new ImportedGeometryInstance { Model = PiecesOfOnePicture(builder.Level.Settings), Position = Center(1, 1) });
        }, static level =>
        {
            foreach (BlendMode mode in s_blendModes)
                ChangeFaces(level, mode.ToString(), area => area with { BlendMode = mode, DoubleSided = false });

            ChangeFaces(level, "double sided", static area => area with { DoubleSided = true });
            ChangeFaces(level, "one sided", static area => area with { DoubleSided = false });

            // The tile with the bump map gets a texture of its own, so the other rooms do not have it.
            Texture bumped = AddBumpedTexture(level);
            ChangeFaces(level, "bump map", area => area with { Texture = bumped, BlendMode = BlendMode.Normal, DoubleSided = false });

            AnimatedTextureSet set = level.Settings.AnimatedTextureSets[0];
            AnimatedTextureFrame frame = set.Frames[0];

            set.AnimationType = AnimatedTextureAnimationType.UVRotate;
            ChangeFaces(level, "scrolling", area => area with
            {
                Texture = frame.Texture,
                TexCoord0 = frame.TexCoord0,
                TexCoord1 = frame.TexCoord1,
                TexCoord2 = frame.TexCoord2,
                TexCoord3 = frame.TexCoord3,
                ParentArea = default,
                BlendMode = BlendMode.Normal,
                DoubleSided = false
            });
        });

        table.Section("Compiled textures");
        table.AskEach("blend mode of a face that is stored as {0}", s_blendModes, (game, mode) => FaceValues(textures.For(game), mode.ToString(), static (info, _) => info[0], static polygon => polygon.BlendMode));
        table.Ask("flags of a face with a bump map of level 2, in hex", game => FaceValues(textures.For(game), "bump map", static (info, size) => size > 20 ? (info[2] & 0x8600).ToString("X4") : null, static _ => null));
        table.Ask("faces of a room of one sector", game => FacesOf(textures.For(game), "one sided"));
        table.Ask("faces of a room of one sector whose faces have two sides", game => FacesOf(textures.For(game), "double sided"));
        table.Ask("faces of it that are marked as having two sides", game => CompiledRoom(textures.For(game), "double sided") is tr_room room
            ? room.Quads.Count(static face => (face.Texture & 0x8000) != 0) + room.Triangles.Count(static face => (face.Texture & 0x8000) != 0)
            : null);
        table.Ask("faces of a room with a split floor whose faces scroll", game => CompiledRoom(textures.For(game), "scrolling") switch
        {
            tr_room room => $"{room.Quads.Count} with 4 corners, {room.Triangles.Count} with 3",
            TombEngineRoom room => $"{room.Polygons.Count(static face => face.Indices.Count == 4)} with 4 corners, {room.Polygons.Count(static face => face.Indices.Count == 3)} with 3",
            _ => null
        });
        table.AskEach("does TRX get texture pages beside the level, for the depth {0}", Enum.GetValues<TrxTextureBitDepth>(), (game, depth) =>
        {
            CompiledProbe probe = textures.For(game);
            probe.Level.Settings.TrxTextureBitDepth = depth;
            return probe.BesideTheLevel("GenerateTrxTexPages").Count > 0;
        });
        table.Ask("areas that two pieces of one picture of 128 pixels take in it, on imported geometry with mapped coordinates",
            game => CompilerStateText.Entries(CompilerStateText.Property(CompilerStateText.RequiredField(textures.For(game).Table<object>("_textureInfoManager"), game == TRVersion.Game.TombEngine ? "_parentRoomTextureAreas" : "_parentTextures"), "Parents"))
                .Where(static area => area is not null && CompilerStateText.Property(area, "Texture") is ImportedGeometryTexture).Select(static area => CompilerStateText.Property(area!, "Area")));
    }

    private static void AskAboutSounds(EngineTable table, ProbeLevel plain)
    {
        // The samples of TR5 are packed by a converter of Windows, so its level has no sounds.
        var sounds = new ProbeLevel(AddPlainRooms, fillGameFolder: static (level, folder) => AddSounds(level, folder));

        table.Section("Compiled sounds");
        table.Ask("entries of the sound map", game => plain.For(game).Table<short[]>("_finalSoundMap").Length);
        table.Ask("entries of the sound map with a sound of the number 600", game => game == TRVersion.Game.TR5 ? null : sounds.For(game).Table<short[]>("_finalSoundMap").Length);
        table.Ask("sounds of a level with two sounds", game => game == TRVersion.Game.TR5 ? null : sounds.For(game).Table<IList>("_finalSoundInfosList").Count);
        table.Ask("samples that go into a level with two sounds", game => game == TRVersion.Game.TR5 ? null : (CompilerStateText.Field(sounds.For(game).Compiler, "_finalSamplesList") as IList)?.Count);
        table.Ask("places in the sound file of the game that the level names", game => game is TRVersion.Game.TR5 or TRVersion.Game.TombEngine ? null : sounds.For(game).Table<IList>("_finalSoundIndicesList").Count);
        table.Ask("sounds that TRX gets beside the level", game => game == TRVersion.Game.TR5 ? null : sounds.For(game).BesideTheLevel("GenerateTrxSFXData").Count);
        table.Ask("warnings with a sound of the number 600 and two catalogs", game => game == TRVersion.Game.TR5 ? null : WarningsBeside(sounds.For(game), plain.For(game)));
        table.AskEach("warnings with {0} samples", [260, 1000, 1004], (game, count) => game == TRVersion.Game.TR5
            ? null
            : WarningsBeside(new ProbeLevel(AddPlainRooms, fillGameFolder: (level, folder) => AddSamples(level, folder, count)).For(game), plain.For(game)));

        // The other engines have no sound numbers for so many.
        table.AskEach("warnings of Tomb Engine with {0} samples", [8192, 8196], (game, count) => game != TRVersion.Game.TombEngine
            ? null
            : WarningsBeside(new ProbeLevel(AddPlainRooms, fillGameFolder: (level, folder) => AddSamples(level, folder, count)).For(game), plain.For(game)));

        table.Section("Compiled files");
        table.Ask("first four bytes of the file", game => Convert.ToHexString(plain.For(game).Output.File.AsSpan()[..4]));
        table.Ask("does the file end with the header of TRNG", game => Encoding.ASCII.GetString(plain.For(game).Output.File.AsSpan()[^8..^4]) == "NGLE");
        table.Ask("fixed version in the header of TRNG", static game => NgHeaderVersion.Fixed(game));
        table.Ask("warnings about a plain level", game => WarningsOf(plain.For(game)));
    }

    private static void AskAboutLimits(EngineTable table, ProbeLevel plain)
    {
        var manyRooms = new ProbeLevel(static builder =>
        {
            for (int slot = 0; slot < ManyRooms - 1; slot++)
                AddApart(builder, "room " + slot);

            Room below = RoomNamed(builder.Level, "room " + (ManyRooms - 2));
            RoomBuilder above = builder.AddRoom("above", 3, 3, below.Position with { Y = Room.DefaultHeight });

            above.Portal(new RectangleInt2(1, 1, 1, 1), PortalDirection.Floor, below);
        }, static level => level.Settings.RearrangeVerticalRooms = false);
        var large = new ProbeLevel(static builder =>
        {
            foreach (int count in new[] { 20, 21 })
            {
                RoomBuilder room = AddApart(builder, $"{count} lights");

                for (int i = 0; i < count; i++)
                    room.Add(LightOf(LightType.Point));
            }

            foreach (int size in new[] { 31, 32 })
                builder.AddRoom($"{size} sectors", size, 3, new VectorInt3(0, 0, size * 4));
        });

        table.Section("Compiled level: limits");
        table.AskEach("warnings with {0} moveables", [255, 256, 1023, 1024], WarningsWithMoveables);
        table.AskEach("warnings with {0} lights in a room", [20, 21], (game, count) => WarningsAbout(large.For(game), $"{count} lights"));
        table.AskEach("warnings with a room of {0} sectors", [31, 32], (game, size) => WarningsAbout(large.For(game), $"{size} sectors"));
        table.Ask($"warnings with a floor portal between the last two of {ManyRooms} rooms", game => WarningsBeside(manyRooms.For(game), plain.For(game)));
        table.Ask("room below the last one, in the level", game => FirstSector(manyRooms.For(game), "above") switch
        {
            tr_room_sector sector => sector.RoomBelow,
            TombEngineRoomSector sector => sector.FloorCollision.Portals.Max(),
            _ => null
        });
        table.Ask("room below the last one, beside the level of TRX", game => manyRooms.For(game).BesideTheLevel("GenerateTrxSectorEdits").OfType<TrxSectorOverwrite>().Select(static edit => edit.RoomBelowExt).Where(static room => room >= 0));

        // The fast mode does not merge static meshes.
        var merged = new ProbeLevel(MergedShape, MergeStatics);

        table.Section("Faces and vertices of a room with a merged static mesh with two sides and a sprite");
        table.Ask("faces, as the editor counts them", game => Counted(merged.For(game)).Faces);
        table.Ask("faces, as the compiler writes them", game => FacesOf(merged.For(game), Place));
        table.Ask("vertices, as the editor counts them", game => Counted(merged.For(game)).Vertices);
        table.Ask("vertices, as the compiler writes them", game => ((ICollection?)Read(CompiledRoom(merged.For(game), Place), "Vertices"))?.Count);
    }

    private static IReadOnlyList<string> WarningsAbout(CompiledProbe probe, string room)
        => [.. probe.Output.Warnings.Where(warning => warning.Contains(room, StringComparison.Ordinal))];

    // The warnings of the one step that makes the items: a whole compile of so many moveables takes long.
    private static object? WarningsWithMoveables(TRVersion.Game game, int count)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder room = builder.AddRoom(Place, 3, 3);
        var reporter = new CollectingProgressReporter();

        InMemoryWad.AddMoveable(builder.Level.Settings, new WadMoveableId(CompileLevels.SecondMoveableId));

        for (int i = 0; i < count; i++)
            room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(CompileLevels.SecondMoveableId), Position = Center(1, 1) });

        string file = Path.Combine(s_pictureFolder, "items.out");
        LevelCompiler compiler = game == TRVersion.Game.TombEngine ? new LevelCompilerTombEngine(builder.Level, file, reporter) : new LevelCompilerClassicTR(builder.Level, file, reporter);

        ((IDictionary)CompilerStateText.RequiredField(compiler, "_roomRemapping")).Add(room.Room, 0);

        if (compiler is LevelCompilerClassicTR)
            CompilerStateText.SetField(compiler, "_sortedRooms", builder.Level.Rooms);

        CompilerStateText.Call(compiler, "PrepareItems");
        return reporter.Warnings;
    }

    private static (int Vertices, int Faces) Counted(CompiledProbe probe)
    {
        RoomNamed(probe.Level, Place).GetGeometryStatistics(out int vertices, out int faces);
        return (vertices, faces);
    }

    private static void MergedShape(LevelBuilder builder)
    {
        RoomBuilder room = builder.AddRoom(Place, 4, 4);

        room.Add(new StaticInstance { WadObjectId = new WadStaticId(0), Position = Center(1, 1) });
        room.Add(new SpriteInstance { Sequence = (int)WadFixture.SpriteSequenceId, Position = Center(2, 2, 1) });
    }

    private static void MergeStatics(Level level)
    {
        WadStatic mesh = level.Settings.WadTryGetStatic(new WadStaticId(0)) ?? throw new InvalidOperationException("The wad has no static mesh.");

        for (int i = 0; i < mesh.Mesh.Polys.Count; i++)
        {
            WadPolygon polygon = mesh.Mesh.Polys[i];
            polygon.Texture.DoubleSided = true;
            mesh.Mesh.Polys[i] = polygon;
        }

        level.Settings.FastMode = false;
        level.Settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(0, true, false, false, false, level.Settings));
    }

    private static void ChangeFaces(Level level, string room, Func<TextureArea, TextureArea> change)
    {
        foreach (Sector sector in RoomNamed(level, room).Sectors)
        {
            foreach (SectorFace face in Enum.GetValues<SectorFace>())
                _ = sector.SetFaceTexture(face, change(sector.GetFaceTexture(face)));
        }
    }

    private static LevelTexture AddBumpedTexture(Level level)
    {
        var texture = new LevelTexture(level.Settings, PictureFile());

        for (int x = 0; x < 4; x++)
        {
            for (int y = 0; y < 4; y++)
                texture.SetBumpMappingLevel(x, y, BumpMappingLevel.Level2);
        }

        level.Settings.Textures.Add(texture);
        return texture;
    }

    private static int FacesOf(CompiledProbe probe, string name)
        => CompiledRoom(probe, name) switch
        {
            tr_room room => room.Quads.Count + room.Triangles.Count,
            TombEngineRoom room => room.Polygons.Count,
            _ => 0
        };

    // The different values that the faces of a room have: for the original games in the words of their texture infos, for Tomb Engine in the faces themselves.
    private static string FaceValues(CompiledProbe probe, string name, Func<ushort[], int, object?> ofTextureInfo, Func<TombEnginePolygon, object?> ofPolygon)
    {
        object room = CompiledRoom(probe, name);

        if (room is TombEngineRoom own)
            return Distinct(own.Polygons.Select(ofPolygon));

        byte[] written = CompilerStateText.Written(writer => CompilerStateText.Call(probe.Table<object>("_textureInfoManager"), "WriteTextureInfos", writer, probe.Level));
        int size = (written.Length - sizeof(int)) / BinaryPrimitives.ReadInt32LittleEndian(written);
        var classic = (tr_room)room;

        return Distinct(classic.Quads.Select(static face => face.Texture).Concat(classic.Triangles.Select(static face => face.Texture)).Select(texture =>
        {
            ReadOnlySpan<byte> info = written.AsSpan(sizeof(int) + (texture & 0x7FFF) * size, size);
            var words = new ushort[size / sizeof(ushort)];

            for (int i = 0; i < words.Length; i++)
                words[i] = BinaryPrimitives.ReadUInt16LittleEndian(info[(i * sizeof(ushort))..]);

            return ofTextureInfo(words, size);
        }));
    }

    private static string Distinct(IEnumerable<object?> values)
        => string.Join(" ", values.Distinct().Select(static value => value?.ToString() ?? "none"));

    // Adds a sound, the catalog of it a second time, and a sound with a high number.
    private static void AddSounds(Level level, string folder)
    {
        CompileLevels.AddSound(level, folder);
        CompileLevels.AddSound(level, folder);

        List<WadSoundInfo> sounds = level.Settings.SoundCatalogs[0].Sounds.SoundInfos;

        sounds.Add(new WadSoundInfo(sounds[0]) { Id = HighSoundId });
        level.Settings.SelectedSounds.Add(HighSoundId);
    }

    // Adds sounds that have four samples each.
    private static void AddSamples(Level level, string folder, int count)
    {
        CompileLevels.AddSound(level, folder);

        List<WadSoundInfo> sounds = level.Settings.SoundCatalogs[0].Sounds.SoundInfos;

        sounds[0].Samples.AddRange(Enumerable.Repeat(sounds[0].Samples[0], 3));

        for (int id = CompileLevels.SoundId + 1; id < CompileLevels.SoundId + count / 4; id++)
        {
            sounds.Add(new WadSoundInfo(sounds[0]) { Id = id });
            level.Settings.SelectedSounds.Add(id);
        }
    }

    // A model of two triangles that show two corners of one picture.
    private static ImportedGeometry PiecesOfOnePicture(LevelSettings settings)
    {
        TexturePictures.ColoredTiles(128, 128, 32, seed: 7).SaveToFile(Path.Combine(s_pictureFolder, "pieces.png"));
        File.WriteAllText(Path.Combine(s_pictureFolder, "pieces.mtl"), "newmtl Pieces\nmap_Kd pieces.png\n");
        File.WriteAllText(Path.Combine(s_pictureFolder, "pieces.obj"), """
            mtllib pieces.mtl
            o Pieces
            usemtl Pieces
            v 0 0 0
            v 256 0 0
            v 256 256 0
            v 0 256 0
            v 512 0 0
            v 768 0 0
            v 768 256 0
            v 512 256 0
            vt 0 0
            vt 0.25 0
            vt 0.25 0.25
            vt 0 0.25
            vt 0.75 0.75
            vt 1 0.75
            vt 1 1
            vt 0.75 1
            f 1/1 2/2 3/3
            f 5/5 6/6 7/7
            """);

        var geometry = new ImportedGeometry();
        ImportedGeometryInfo info = ImportedGeometryInfo.Default;

        info.Name = "Pieces";
        info.Path = Path.Combine(s_pictureFolder, "pieces.obj");
        info.MappedUV = true;

        settings.ImportedGeometries.Add(geometry);
        settings.ImportedGeometryUpdate(geometry, info);
        return geometry;
    }

    // The bytes of a level file with the packed part of a TR4 file unpacked, which holds its rooms.
    private static byte[] GeometryOf(byte[] file)
    {
        const int pageCounts = 3 * sizeof(ushort);
        const int texturesBeforeGeometry = 3;

        if (!file.AsSpan(0, 3).SequenceEqual("TR4"u8))
            return file;

        int position = sizeof(int) + pageCounts;

        for (int i = 0; i < texturesBeforeGeometry; i++)
            position += 2 * sizeof(int) + BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(position + sizeof(int)));

        int packed = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(position + sizeof(int)));
        const byte zlibHeader = 0x78;

        // The rooms of a TR5 file are not packed.
        return packed > 0 && file[position + 2 * sizeof(int)] == zlibHeader
            ? ZLib.DecompressData(new MemoryStream(file, position + 2 * sizeof(int), packed))
            : file;
    }

    [GeneratedRegex(@"(?<=Stray shiny effect found on ).+(?=\. Ign)|(?<=[Rr]oom )('[^']*'|\w+( \d+)?)|(?<=\()[-\d]+, [-\d]+(?=\))|(?<=at )\S+ \S+")]
    private static partial Regex PlaceInWarning();
}
