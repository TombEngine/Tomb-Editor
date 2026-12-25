using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Analysis.Sounds;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Texturing;
using TombLib.LevelData.Triggers;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Data.Tests.LevelData;

public partial class EngineRulesGoldenTests
{
    private static readonly BlendMode[] s_blendModes = Enum.GetValues<BlendMode>();

    // Slots that every game or most games have, by their names in Tomb Engine.
    private static readonly string[] s_slots =
        ["LARA", "KEY_ITEM1", "KEY_HOLE1", "PUZZLE_ITEM1", "PUZZLE_HOLE1", "PUZZLE_DONE1", "SWITCH_TYPE1", "DOOR_TYPE1", "SMALLMEDI_ITEM", "TEETH_SPIKES", "AI_GUARD", "BRIDGE_FLAT"];

    private static readonly (int Rate, int Bits)[] s_sampleFormats = [(11025, 8), (11025, 16), (22050, 8), (22050, 16), (44100, 8), (44100, 16)];

    private static void AskAboutTextures(EngineTable table)
    {
        table.Section("Textures");
        table.AskEach("offered as a blend mode: {0}", s_blendModes, static (game, mode) => IsOffered(mode, SettingsOf(game, static settings => settings.GameEnableExtraBlendingModes = false)));
        table.AskEach("offered as a blend mode with the extra ones on: {0}", s_blendModes,
            static (game, mode) => IsOffered(mode, SettingsOf(game, static settings => settings.GameEnableExtraBlendingModes = true)));
        table.AskEach("offered as a blend mode in a wad: {0}", s_blendModes, static (game, mode) => EngineSpec.Of(game).Textures.WadBlendModes.Contains(mode));
        table.AskEach("blend mode found in a texture with pixels of the alpha {0}", new byte[] { 0, 1, 128, 254, 255 }, static (game, alpha) =>
        {
            ImageC image = ImageC.CreateNew(16, 2);

            for (int x = 0; x < image.Width; x++)
            {
                image.SetPixel(x, 0, 10, 20, 30, 255);
                image.SetPixel(x, 1, 10, 20, 30, alpha);
            }

            return image.HasAlpha(EngineSpec.Of(game).Textures.HasAlphaBlending, 0, 0, image.Width, image.Height);
        });
        table.AskEach("offered as a kind of animated texture: {0}", Enum.GetValues<AnimatedTextureAnimationType>(), static (game, type) => EngineSpec.Of(game).Textures.AnimatedTextureKinds.Contains(type));
        table.AskEach("reason why a kind of animated texture is refused: {0}", Enum.GetValues<AnimatedTextureAnimationType>(),
            static (game, type) => AnimatedTextureLimits.DescribeUnsupported(game, type));
    }

    private static void AskAboutSounds(EngineTable table)
    {
        table.Section("Sounds");
        table.Ask("are the samples in MAIN.SFX instead of the level file", static game => EngineSpec.Of(game).Sounds.HasMainSfx);
        table.Ask("samples found of a sound with one that is missing (-1 means not asked)",
            static game => new WadSoundInfo(1) { Samples = [new WadSample("missing.wav")] }.SampleCount(SettingsOf(game), []));
        table.Ask("name of the sound 6 in a level without a catalog", static game => TrCatalog.GetOriginalSoundName(game, 6));
        table.Ask("name of a sound of the level that no catalog has", static game =>
        {
            Level level = RoomIn(game).Room.Level;
            level.Settings.SelectedSounds.Add(6);
            return LevelSounds.Of(level.Settings).Single(static sound => sound.Id == 6).Name;
        });
        table.Ask("Tomb Engine sound that stands for the sound 6", static game => TrCatalog.GetTombEngineSound(game, 6));
        table.Ask("Tomb Engine sound that stands for the sound 400", static game => TrCatalog.GetTombEngineSound(game, 400));
        table.Ask("sound catalog of a new level", static game =>
        {
            LevelSettings settings = SettingsOf(game);
            return settings.LoadDefaultSoundCatalog() ? settings.SoundCatalogs.Single().Path.Replace('\\', '/').Split('/')[^1] : null;
        });
        table.Ask("sound map size of a level file that is read", static game => TrCatalog.PredictSoundMapSize(game, false, 0));
        table.Ask("sound map size of a level file with 2048 marked by TRNG that is read", static game => TrCatalog.PredictSoundMapSize(game, true, 2048));

        table.Section("Sounds: samples as they go into a level");
        table.Ask("format of a sample that is taken as it is", static game => FormatTakenAsItIs(game, SettingsOf(game)));
        table.Ask("format of a sample that is taken as it is, with an own rate of 44100 Hz",
            static game => FormatTakenAsItIs(game, SettingsOf(game, static settings => (settings.EnableCustomSampleRate, settings.CustomSampleRate) = (true, 44100))));
        table.Ask("warnings about a short sample", static game => SampleWarnings(game, 1));
        table.Ask("warnings about a sample of 257 kbytes", static game => SampleWarnings(game, 257));
        table.Ask("warnings about a sample that is missing", static game => SampleWarnings(game, 0));
        table.Ask("warnings about a level without samples", static game =>
        {
            var reporter = new CollectingProgressReporter();
            _ = WadSample.CompileSamples([], SettingsOf(game), false, reporter);
            return reporter.Warnings.SingleOrDefault();
        });
    }

    private static void AskAboutWads(EngineTable table)
    {
        table.Section("Wads: slots with a meaning");
        table.Ask("slot of the horizon", static game => EngineSpec.Of(game).Wads.HorizonSlot);
        table.Ask("name of the slot of the horizon", static game => EngineSpec.Of(game).Wads.HorizonSlot is { } slot ? new WadMoveableId(slot).ShortName(game) : null);
        table.Ask("slots that are waterfalls", static game => SlotsThat(id => EngineSpec.Of(game).Wads.WaterfallSlots.Contains(id.TypeId)));
        table.Ask("slots that are binoculars or a target view", static game => SlotsThat(id => EngineSpec.Of(game).Wads.OpticsSlots.Contains(id.TypeId)));
        table.Ask("slots that nothing bumps into", static game => SlotsThat(id => EngineSpec.Of(game).Wads.SlotsWithoutCollision.Contains(id.TypeId)));
        table.Ask("slots that are 512 units wide and deep", static game => SlotsThat(id => EngineSpec.Of(game).Wads.SlotsWithFixedWidth.Contains(id.TypeId)));
        table.Ask("slot of the skin of Lara", static game => TrCatalog.GetMoveableSkin(game, 0));
        table.Ask("slots of AI objects", static game => SlotsThat(id => TrCatalog.IsMoveableAI(game, id.TypeId)));
        table.Ask("slot of the 3D form of the object in slot 99", static game => TrCatalog.GetSubstituteID(game, ClassicPistols));
        table.Ask("is there an object with a 3D form of its own", static game => SlotsThat(id => TrCatalog.GetSubstituteID(game, id.TypeId) != id.TypeId) is not null);
        table.Ask("name of the first animation of Lara", static game => TrCatalog.GetAnimationName(game, 0, 0));
        table.Ask("name of the state 2 of Lara", static game => TrCatalog.GetStateName(game, 0, 2));

        table.Section("Wads: what a slot is sorted as");
        table.AskEach("slot of {0}", s_slots, static (game, name) => SlotLike(game, name));
        table.AskEach("group of {0}", s_slots, static (game, name) => SlotLike(game, name) is { } id ? PlaceableCategories.OfMoveable(game, id) : (PlaceableCategory?)null);
        table.AskEach("Tomb Engine slot of {0}", s_slots, static (game, name) => SlotLike(game, name) is { } id ? PlaceableCategories.TombEngineSlotOf(game, id) : null);
        table.AskEach("part that it plays in the way through a level: {0}", s_slots, static (game, name) => SlotLike(game, name) is { } id ? PlayRoles.Of(game, id) : (PlayRole?)null);
        table.AskEach("quest item: {0}", s_slots, static (game, name) => SlotLike(game, name) is { } id ? QuestItem.Of(game, id) : null);
        table.AskEach("type of a new trigger for {0}", s_slots, static (game, name) => SlotLike(game, name) is { } id ? TriggerTypeDefaults.OfMoveable(game, id) : null);
        table.Ask("Tomb Engine slot of the sprite sequence in slot 463", static game => PlaceableCategories.TombEngineSpriteSlotOf(game, WadFixture.SpriteSequenceId));
        table.AskEach("group of the static mesh in slot {0}", new uint[] { 5, 50 }, static (game, id) => PlaceableCategories.OfStatic(game, StaticThat(id, shatters: false)));
        table.AskEach("group of the static mesh in slot {0} that shatters in the wad", new uint[] { 5, 50 }, static (game, id) => PlaceableCategories.OfStatic(game, StaticThat(id, shatters: true)));

        table.Section("Wads: what is reported as a problem");
        table.Ask("largest size of a sprite, in pixels", static game => WadValidator.MaxSpriteSize(game));
        table.Ask("fewest bones, each turned about two axes, whose frame is too large", static game => FewestBonesThatAreTooMany(game, new Vector3(10.0f, 20.0f, 30.0f)));
        table.Ask("fewest bones, each turned about one axis, whose frame is too large", static game => FewestBonesThatAreTooMany(game, new Vector3(0.0f, 20.0f, 0.0f)));
        table.AskEach("the animation command {0}", Enum.GetValues<WadAnimCommandType>(), static (game, type) =>
        {
            WadMoveable moveable = MoveableWithBones(1, Vector3.Zero);
            moveable.Animations[0].AnimCommands.Add(new WadAnimCommand { Type = type });
            return Problems(game, moveable).Contains(WadProblemKind.CommandNotInGame);
        });
        table.Ask("a shiny face of a mesh lit by its vertex colors",
            static game => Problems(game, WadFixture.Static(SomeStatic, WadFixture.GradientTexture(16, 16), WadMeshLightingType.VertexColors)).Contains(WadProblemKind.ShineOnVertexColors));
        table.Ask("a face with 300 pixels of a texture",
            static game => Problems(game, WadFixture.Static(SomeStatic, WadFixture.GradientTexture(600, 600), WadMeshLightingType.Normals)).Contains(WadProblemKind.FaceTextureTooLarge));
        table.AskEach("a mesh without normals, lit by its {0}", Enum.GetValues<WadMeshLightingType>(), static (game, lighting) =>
        {
            WadStatic wadStatic = WadFixture.Static(SomeStatic, WadFixture.GradientTexture(16, 16), lighting);
            wadStatic.Mesh.VertexNormals.Clear();
            return Problems(game, wadStatic).Contains(WadProblemKind.MeshWithoutNormals);
        });
        table.Ask("a mesh without colors, lit by its vertex colors", static game =>
        {
            WadStatic wadStatic = WadFixture.Static(SomeStatic, WadFixture.GradientTexture(16, 16), WadMeshLightingType.VertexColors);
            wadStatic.Mesh.VertexColors.Clear();
            return Problems(game, wadStatic).Contains(WadProblemKind.MeshWithoutVertexColors);
        });
    }

    private static void AskAboutPlayability(EngineTable table)
    {
        table.Section("The way through a level");
        table.Ask("does Lara get through a passage of 512 units", static game =>
        {
            RoomBuilder room = RoomIn(game, 9, 5).Ceiling(new RectangleInt2(4, 1, 4, 3), 512);
            room.Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = new Vector3(1.5f * Level.SectorSizeUnit, 0.0f, 2.5f * Level.SectorSizeUnit) });
            return PlayabilityAnalysis.Run(room.Room.Level).Reached.ContainsKey(new RoomCell(room.Room, 7, 2));
        });
        table.Ask("message when no trigger finishes the level", static game => PlayabilityText.NoFinish(game).Message);
        table.Ask("message about a door that no trigger names",
            static game => PlayabilityText.Of(new DoorReach(MoveableOf(3), PlayRole.Door, false, [], null, PlayProblem.NoTrigger, null), game)?.Message);
        table.Ask("message about a hole that no trigger names",
            static game => PlayabilityText.Of(new LockReach(MoveableOf(3), PlayRole.KeyHole, null, [], null, PlayProblem.NoTrigger, []), game)?.Message);
    }

    private static void AskAboutLimits(EngineTable table)
    {
        table.Section("Limits, by the catalogs (0 means that the catalog has none)");
        table.AskEach("{0}", Enum.GetValues<Limit>(), static (game, limit) => TrCatalog.GetLimit(game, limit));

        table.Section("Limits, as a level is measured against them");
        table.Ask("size of a room, in sectors", static game => EngineSpec.Of(game).Limits.RoomSize);
        table.Ask("rooms", static game => EngineSpec.Of(game).Limits.RoomCount);
        table.Ask("rooms joined by floor portals", static game => EngineSpec.Of(game).Limits.VerticalRoomCount);
        table.Ask("moveables", static game => EngineSpec.Of(game).Limits.MoveableCount);
        table.Ask("moveables without trouble", static game => EngineSpec.Of(game).Limits.MoveableSafeCount);
        table.Ask("lights in a room", static game => EngineSpec.Of(game).Limits.RoomLightCount);
        table.Ask("vertices in a room", static game => EngineSpec.Of(game).Limits.RoomVertexCount);
        table.Ask("faces in a room", static game => EngineSpec.Of(game).Limits.RoomFaceCount);
        table.Ask("height of a floor", static game => EngineSpec.Of(game).Limits.FloorHeight);
        table.Ask("boxes", static game => EngineSpec.Of(game).Limits.BoxCount);
        table.Ask("overlaps of boxes", static game => EngineSpec.Of(game).Limits.OverlapCount);
        table.Ask("texture pages", static game => EngineSpec.Of(game).Limits.TexturePages);
        table.Ask("texture infos", static game => EngineSpec.Of(game).Limits.TextureInfos);
    }

    private static bool IsOffered(BlendMode mode, LevelSettings settings)
        => settings.Engine.Textures.BlendModes(settings).Contains(mode);

    private static string? SlotsThat(Func<WadMoveableId, bool> matches)
    {
        uint[] slots = [.. Enumerable.Range(0, 2000).Select(static id => (uint)id).Where(id => matches(new WadMoveableId(id)))];
        return slots.Length == 0 ? null : string.Join(" ", slots);
    }

    private static WadStatic StaticThat(uint id, bool shatters)
        => new(new WadStaticId(id)) { Shatter = shatters };

    private static HashSet<WadProblemKind> Problems(TRVersion.Game game, IWadObject wadObject)
    {
        var wad = new Wad2 { GameVersion = game };

        if (wadObject is WadMoveable moveable)
            wad.Moveables.Add(moveable.Id, moveable);
        else
            wad.Statics.Add(((WadStatic)wadObject).Id, (WadStatic)wadObject);

        return [.. WadValidator.Validate(wad).Select(static problem => problem.Kind)];
    }

    private static WadMoveable MoveableWithBones(int count, Vector3 angles)
    {
        var moveable = new WadMoveable(new WadMoveableId(SomeMoveable));
        var frame = new WadKeyFrame();

        for (int bone = 0; bone < count; bone++)
        {
            moveable.Bones.Add(new WadBone());
            frame.Angles.Add(new WadKeyFrameRotation { Rotations = angles });
        }

        var animation = new WadAnimation();
        animation.KeyFrames.Add(frame);
        moveable.Animations.Add(animation);
        return moveable;
    }

    private static int? FewestBonesThatAreTooMany(TRVersion.Game game, Vector3 angles)
    {
        for (int bones = 1; bones <= 300; bones++)
        {
            if (Problems(game, MoveableWithBones(bones, angles)).Contains(WadProblemKind.FrameTooLarge))
                return bones;
        }

        return null;
    }

    // A sample in another format goes through a converter of the operating system, so only the format that needs none is asked for.
    private static string FormatTakenAsItIs(TRVersion.Game game, LevelSettings settings)
    {
        return string.Join(" or ", s_sampleFormats.Where(format =>
        {
            byte[] file = Wave(format.Rate, format.Bits, 1);
            return CompiledSample(settings, file, new CollectingProgressReporter()).Data.SequenceEqual(file);
        }).Select(static format => $"{format.Rate} Hz with {format.Bits} bits"));
    }

    private static string? SampleWarnings(TRVersion.Game game, int kilobytes)
    {
        var reporter = new CollectingProgressReporter();

        if (kilobytes == 0)
        {
            _ = CompiledSample(SettingsOf(game), null, reporter);
        }
        else
        {
            // The one that is taken as it is has the most to say about its size; a sample that has to be converted is not the same on every operating system.
            (int rate, int bits) = s_sampleFormats.Single(format => FormatTakenAsItIs(game, SettingsOf(game)) == $"{format.Rate} Hz with {format.Bits} bits");
            _ = CompiledSample(SettingsOf(game), Wave(rate, bits, kilobytes), reporter);
        }

        return reporter.Warnings.Count == 0 ? null : string.Join(" ", reporter.Warnings);
    }

    // Compiles one sample from a file of its own folder; no content means that the file is missing. The folder goes out of the warnings, since it is a new one in every run.
    private static WadSample CompiledSample(LevelSettings settings, byte[]? file, CollectingProgressReporter reporter)
    {
        string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(folder);

        try
        {
            if (file is not null)
                File.WriteAllBytes(Path.Combine(folder, "sample.wav"), file);

            settings.WadSoundPaths.Clear();
            settings.WadSoundPaths.Add(new WadSoundPath(folder));

            var collected = new CollectingProgressReporter();
            SortedDictionary<int, WadSample> samples = WadSample.CompileSamples([new WadSoundInfo(1) { Samples = [new WadSample("sample.wav")] }], settings, false, collected);

            reporter.Warnings.AddRange(collected.Warnings.Select(warning => warning.Replace(folder + Path.DirectorySeparatorChar, string.Empty)));
            return samples[0];
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // A wave file of one channel that is as many kilobytes long.
    private static byte[] Wave(int rate, int bits, int kilobytes)
    {
        const int headerSize = 44;
        int length = kilobytes * 1024 - headerSize;

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        writer.Write("RIFF"u8);
        writer.Write(36 + length);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * bits / 8);
        writer.Write((short)(bits / 8));
        writer.Write((short)bits);
        writer.Write("data"u8);
        writer.Write(length);

        for (int i = 0; i < length; i++)
            writer.Write((byte)(i % 250 + 1));

        writer.Flush();
        return stream.ToArray();
    }
}
