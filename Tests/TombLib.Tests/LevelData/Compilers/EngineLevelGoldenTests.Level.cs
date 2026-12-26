using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

// The level with connected rooms: light effects that meet at portals and over water, faces of every kind, static meshes that are merged into rooms, colored objects and sounds.
public partial class EngineLevelGoldenTests
{
    private const int Click = Level.FullClickHeight;

    // A slot that no engine takes for something special, and the slots whose sounds TRNG keeps in places of its own.
    private const uint ColoredSlot = 41;
    private const uint MotorBoatSlot = 465;
    private const uint RubberBoatSlot = 467;

    private const uint FirstMergedMesh = 20;
    private const int MissingSprite = 999;
    private const int UnindexedSound = 9;
    private const int HighSound = 600;
    private const int SilentSound = 11;
    private const int UnknownSound = 700;

    // The sounds of the boats. TRNG keeps copies of them for the objects in the slots above.
    private static readonly int[] s_boatSounds = [307, 308];

    // The rooms are connected in this order, so an effect meets the same one of the same and of another strength, and another one.
    private static readonly (RoomLightEffect Effect, byte Strength)[] s_effects =
    [
        (RoomLightEffect.None, 0), (RoomLightEffect.Reflection, 2), (RoomLightEffect.Glow, 2), (RoomLightEffect.Glow, 2), (RoomLightEffect.Glow, 3), (RoomLightEffect.Movement, 1),
        (RoomLightEffect.Movement, 1), (RoomLightEffect.Movement, 3), (RoomLightEffect.GlowAndMovement, 2), (RoomLightEffect.GlowAndMovement, 2), (RoomLightEffect.Mist, 2), (RoomLightEffect.Default, 1)
    ];

    private static readonly BlendMode[] s_blendModes = Enum.GetValues<BlendMode>();

    private static Level BuildConnectedLevel(TRVersion.Game engine)
    {
        Level level = CompileLevels.Build(AddConnectedRooms, engine);
        LevelSettings settings = level.Settings;

        foreach (BlendMode mode in s_blendModes)
            ChangeFaces(level, "faces " + mode, area => area with { BlendMode = mode });

        ChangeFaces(level, "faces with two sides", static area => area with { DoubleSided = true });

        LevelTexture texture = settings.Textures[0];
        texture.ResizeBumpMappingInfos(4, 4);
        texture.SetBumpMappingLevel(3, 0, BumpMappingLevel.Level1);
        texture.SetBumpMappingLevel(0, 1, BumpMappingLevel.Level2);
        texture.SetBumpMappingLevel(1, 1, BumpMappingLevel.Level3);

        settings.AnimatedTextureSets[0].AnimationType = AnimatedTextureAnimationType.UVRotate;

        settings.Room32BitLighting = true;
        settings.AgressiveFloordataPacking = true;
        settings.AgressiveTexturePacking = true;
        settings.TrxUseAlternateGroups = true;
        settings.TrxConvertFlybysToCinematicFrames = true;
        settings.Tr5LaraType = Tr5LaraType.Catsuit;
        settings.Tr5WeatherType = Tr5WeatherType.Rain;

        return level;
    }

    private static void AddConnectedRooms(LevelBuilder builder)
    {
        AddEffects(builder);

        foreach (string name in s_blendModes.Select(static mode => "faces " + mode).Append("faces with two sides"))
            AddApart(builder, name).FloorCorners(1, 1, Click, 0, 0, 0);

        AddMergedMeshes(builder);
        AddColoredObjects(builder);

        builder.AddFlipRoom(AddApart(builder, "flip").Room, group: 3).Room.Name = "flipped";

        // Fast cameras, so that few frames are made of them.
        RoomBuilder cameras = AddApart(builder, "cameras");

        foreach (short number in new short[] { 0, 1 })
            cameras.Add(new FlybyCameraInstance { Position = Center(1, 1, 2 + number), Sequence = 1, Number = (ushort)number, Speed = 90.0f, Fov = 60.0f });
    }

    // A row of rooms, each connected with the next one, each over a pool, and each with a light.
    private static void AddEffects(LevelBuilder builder)
    {
        const int size = 5;
        RoomBuilder? last = null;

        for (int i = 0; i < s_effects.Length; i++)
        {
            (RoomLightEffect effect, byte strength) = s_effects[i];
            RoomBuilder room = builder.AddRoom($"{i} {effect} {strength}", size, size, new VectorInt3(i * (size - 2), 0, 0));
            RoomBuilder pool = builder.AddRoom($"{i} below", size, size, new VectorInt3(i * (size - 2), -4 * Click, 0), ceiling: 4 * Click);

            room.Room.Properties.LightEffect = effect;
            room.Room.Properties.LightEffectStrength = strength;
            room.Room.Properties.LightInterpolationMode = i % 4 == 3 ? RoomLightInterpolationMode.NoInterpolate : RoomLightInterpolationMode.Default;
            room.Room.Properties.AmbientLight = new Vector3(0.2f + 0.05f * i, 0.5f, 0.8f - 0.05f * i);
            pool.Room.Properties.Type = i % 3 == 2 ? RoomType.Quicksand : RoomType.Water;
            pool.Room.Properties.LightEffectStrength = 1;

            room.Add(new LightInstance(LightType.Point) { Position = Center(1, 3, 2), Color = new Vector3(1.0f, 0.6f, 0.2f), Intensity = 0.8f, OuterRange = 4.0f });
            room.Portal(new RectangleInt2(2, 2, 2, 2), PortalDirection.Floor, pool.Room);
            last?.Portal(new RectangleInt2(size - 1, 1, size - 1, size - 2), PortalDirection.WallPositiveX, room.Room);
            last = room;
        }
    }

    // Static meshes whose vertices glow and move and whose faces have two sides, each merged in another way.
    private static void AddMergedMeshes(LevelBuilder builder)
    {
        LevelSettings settings = builder.Level.Settings;
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };
        WadTexture texture = WadFixture.CheckerTexture(32, 32);
        uint id = FirstMergedMesh;

        foreach ((string way, bool shadesAsEffect, bool tintAsAmbient, bool clearShades) in new[] { ("plain", false, false, false), ("shades as effect", true, false, false), ("tint as ambient", false, true, false), ("clear shades", false, false, true) })
        {
            WadStatic mesh = WadFixture.Static(id, texture, WadMeshLightingType.VertexColors);
            mesh.Mesh = WadFixture.Mesh("Merged " + way, 6, texture, (int)id, WadMeshLightingType.VertexColors, skinned: true);

            for (int i = 0; i < mesh.Mesh.Polys.Count; i++)
            {
                WadPolygon polygon = mesh.Mesh.Polys[i];
                polygon.Texture.DoubleSided = true;
                mesh.Mesh.Polys[i] = polygon;
            }

            wad.Statics.Add(new WadStaticId(id), mesh);
            settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(id, true, shadesAsEffect, tintAsAmbient, clearShades, settings));
            AddApart(builder, "merged mesh, " + way).Add(new StaticInstance { WadObjectId = new WadStaticId(id), Position = Center(1, 1), Color = new Vector3(0.9f, 0.7f, 0.5f) });
            id++;
        }

        settings.Wads.Add(InMemoryWad.Create(wad));
    }

    private static void AddColoredObjects(LevelBuilder builder)
    {
        LevelSettings settings = builder.Level.Settings;
        var color = new Vector3(1.0f, 0.6f, 0.2f);
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        WadMoveable moveable = WadFixture.BareMoveable(ColoredSlot, WadFixture.StripeTexture(32, 32));
        moveable.Animations.Add(TurnAboutEachAxis());
        wad.Moveables.Add(moveable.Id, moveable);
        settings.Wads.Add(InMemoryWad.Create(wad));

        foreach (uint boat in new[] { MotorBoatSlot, RubberBoatSlot })
            InMemoryWad.AddMoveable(settings, new WadMoveableId(boat));

        AddApart(builder, "colored moveable").Add(new MoveableInstance { WadObjectId = new WadMoveableId(ColoredSlot), Position = Center(1, 1), Color = color, Ocb = 3 });

        RoomBuilder sprites = AddApart(builder, "sprites");
        sprites.Add(new SpriteInstance { Sequence = (int)WadFixture.SpriteSequenceId, Frame = 1, Position = Center(1, 1, 1), Color = color });
        sprites.Add(new SpriteInstance { Sequence = MissingSprite, Position = Center(2, 2, 1) });
    }

    // Turns about one axis, which TR2 and later store in one word.
    private static WadAnimation TurnAboutEachAxis()
    {
        Vector3[] turns = [new(31.0f, 0.0f, 0.0f), new(0.0f, 47.0f, 0.0f), new(0.0f, 0.0f, 63.0f), new(31.0f, 47.0f, 63.0f)];
        WadAnimation animation = WadFixture.Animation("Turns", 1, 0, turns.Length, 1, 0, 0);

        for (int i = 0; i < turns.Length; i++)
            animation.KeyFrames[i].Angles[0] = new WadKeyFrameRotation { Rotations = turns[i] };

        return animation;
    }

    // The catalog is added twice, and its sounds are one that the sound file of the game does not have, one with a high number, one whose sample file is missing and those of the boats. One selected
    // sound is in no catalog.
    private static void AddSounds(Level level, string folder, bool alsoForTr5 = false)
    {
        CompileLevels.AddSound(level, folder, alsoForTr5);
        CompileLevels.AddSound(level, folder, alsoForTr5);

        if (level.Settings.SoundCatalogs.Count == 0)
            return;

        List<WadSoundInfo> sounds = level.Settings.SoundCatalogs[0].Sounds.SoundInfos;

        foreach (int id in new[] { UnindexedSound, HighSound }.Concat(s_boatSounds))
        {
            sounds.Add(new WadSoundInfo(sounds[0]) { Id = id, Indexed = id != UnindexedSound });
            level.Settings.SelectedSounds.Add(id);
        }

        sounds.Add(new WadSoundInfo(sounds[0]) { Id = SilentSound, Samples = [new WadSample("missing.wav")] });
        level.Settings.SelectedSounds.AddRange([SilentSound, UnknownSound]);
    }

    // Adds a room that touches no other one.
    private static RoomBuilder AddApart(LevelBuilder builder, string name)
    {
        const int size = 4;
        const int inARow = 12;
        const int distance = size + 1;
        const int behindTheEffects = 8;
        int index = builder.Level.ExistingRooms.Count();

        return builder.AddRoom(name, size, size, new VectorInt3(index % inARow * distance, 0, behindTheEffects + index / inARow * distance));
    }

    private static void ChangeFaces(Level level, string room, Func<TextureArea, TextureArea> change)
    {
        foreach (Sector sector in level.ExistingRooms.Single(other => other.Name == room).Sectors)
        {
            foreach (SectorFace face in Enum.GetValues<SectorFace>())
                _ = sector.SetFaceTexture(face, change(sector.GetFaceTexture(face)));
        }
    }

    private static Vector3 Center(int x, int z, int clicksUp = 0)
        => new((x + 0.5f) * Level.SectorSizeUnit, clicksUp * Click, (z + 0.5f) * Level.SectorSizeUnit);
}
