using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Engines;
using TombLib.LevelData.LevelOptions;
using TombLib.LevelData.Lighting;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Data.Tests.LevelData;

public partial class EngineRulesGoldenTests
{
    private static void AskAboutVersions(EngineTable table)
    {
        table.Section("Engines and files");
        table.Ask("which original game does it extend", static game => game.Native());
        table.Ask("is it one of the TRNG engines", static game => game.IsNG());
        table.Ask("is it one of the TRX engines", static game => game.IsTRX());
        table.Ask("is it one of the TRNG engines, asked of a level", static game => new LevelBuilder(game).Level.IsNG);
        table.Ask("is it Tomb Engine, asked of a level", static game => new LevelBuilder(game).Level.IsTombEngine);
        table.Ask("is it one of the TRX engines, asked of a level", static game => new LevelBuilder(game).Level.IsTRX);
        table.Ask("can a level be made for it", static game => TRVersion.AllVersions.Contains(game));
        table.Ask("can a wad be made for it", static game => TRVersion.NativeVersions.Contains(game));
        table.Ask("is it the engine of new level settings", static game => new LevelSettings().GameVersion == game);
        table.Ask("is it the engine of a simple new level", static game => Level.CreateSimpleLevel().Settings.GameVersion == game);
        table.Ask("is it the engine of a new wad", static game => new Wad2().GameVersion == game);
        table.Ask("name of the engine in a path", static game => SettingsOf(game).GetVariable(VariableType.EngineVersion));
        table.Ask("name of the sound engine in a path", static game => SettingsOf(game).GetVariable(VariableType.SoundEngineVersion));
        table.Ask("ending of the level file", static game =>
        {
            LevelSettings settings = SettingsOf(game, static settings => settings.GameLevelFilePath = "level.xyz");
            settings.ConvertLevelExtension();
            return settings.GameLevelFilePath;
        });
        table.Ask("ending of the level file of a simple new level", static game => Path.GetExtension(Level.CreateSimpleLevel(game).Settings.GameLevelFilePath));
        table.Ask("is the path of the program moved into its Bin folder", static game =>
        {
            string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(Path.Combine(folder, "Bin", "x64"));

            try
            {
                File.WriteAllText(Path.Combine(folder, "Bin", "x64", "engine.exe"), string.Empty);
                return SettingsOf(game, settings => settings.GameExecutableFilePath = Path.Combine(folder, "engine.exe")).ConvertLegacyTombEngineExecutablePath();
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    private static void AskAboutLevelOptions(EngineTable table)
    {
        table.Section("Options of a level");
        table.AskEach("does the option do anything: {0}", Enum.GetValues<LevelOption>(), static (game, option) => EngineSpec.Of(game).Options.IsUsed(option));
        table.AskEach("is the option listed as unused: {0}", Enum.GetValues<LevelOption>(), static (game, option) => EngineSpec.Of(game).Options.Unused.Contains(option));
        table.Ask("can the font and the sky be chosen, asked of the engine alone", static game => EngineSpec.Of(game).Options.IsUsed(LevelOption.FontAndSky));
        table.Ask("can the lens flare be set", static game => EngineSpec.Of(game).Rooms.HasLensFlareSwitch);
    }

    private static void AskAboutRooms(EngineTable table)
    {
        table.Section("Rooms");
        table.AskEach("offered as the type of a room: {0}", Enum.GetValues<RoomType>(), static (game, type) => EngineSpec.Of(game).Rooms.Types.Contains(type));
        table.AskEach("highest strength of the type of a room: {0}", Enum.GetValues<RoomType>(), static (game, type) => EngineSpec.Of(game).Rooms.MaxTypeStrength(type));
        table.Ask("can a room have a light effect", static game => EngineSpec.Of(game).Rooms.HasLightEffect);
        table.Ask("can a room have a reverb, asked of the room", static game => EngineSpec.Of(game).Rooms.HasReverb);
        table.Ask("can a room have a reverb, asked of the engine", static game => EngineSpec.Of(game).Rooms.HasReverb);
        table.Ask("how many reverbs are offered", static game => EngineSpec.Of(game).Rooms.ReverbCount(SettingsOf(game)));
        table.Ask("how many reverbs are offered, with the extra reverbs on",
            static game => EngineSpec.Of(game).Rooms.ReverbCount(SettingsOf(game, static settings => settings.GameEnableExtraReverbPresets = true)));
        table.Ask("highest flip group offered", static game => EngineSpec.Of(game).Rooms.MaxFlipGroup(SettingsOf(game, static settings => settings.TrxUseAlternateGroups = false)));
        table.Ask("highest flip group offered, with the TRX flip groups on",
            static game => EngineSpec.Of(game).Rooms.MaxFlipGroup(SettingsOf(game, static settings => settings.TrxUseAlternateGroups = true)));
        table.Ask("is the ambient light only gray", static game => !EngineSpec.Of(game).Lights.HasColor);
        table.Ask("ambient light that is kept of an orange one", static game => Invariant.V(RoomAmbientLight.ForVersion(new Vector3(1.0f, 0.5f, 0.25f), game)));
        table.Ask("largest size of a room, in sectors", static game => EngineSpec.Of(game).LimitOf(Limit.RoomDimensions));
        table.Ask("largest size of a room when oversized rooms are allowed, in sectors",
            static game => RoomResize.MaxDimensions(EngineSpec.Of(game).LimitOf(Limit.RoomDimensions), allowOversized: true));
        table.Ask("is a room sprite of no wad reported as missing", static game =>
        {
            SpriteInstance sprite = Placed(game, new SpriteInstance { Sequence = 9999 });
            return new MissingObjectCheck().Run(sprite.Room.Level).Any();
        });

        table.Section("Order of the rooms in the level file");
        table.Ask("fewest rooms, the last two joined by a floor portal, that get another order", static game => FewestRoomsInAnotherOrder(game, rearrange: true));
        table.Ask("the same with the room order option off", static game => FewestRoomsInAnotherOrder(game, rearrange: false));
        table.Ask("fewest rooms, all joined by floor portals, that are warned about", static game => FewestJoinedRoomsWarnedAbout(game));
        table.Ask("warning about too many rooms joined by floor portals", static game => WarningsAboutJoinedRooms(game, StackedRooms(game, 256, joined: 256)));
    }

    private static void AskAboutSectors(EngineTable table)
    {
        table.Section("Sectors and heights");
        table.Ask("can a wall be climbed", static game => EngineSpec.Of(game).Sectors.HasClimbing);
        table.Ask("can a ceiling be a monkey swing", static game => EngineSpec.Of(game).Sectors.HasMonkeySwing);
        table.Ask("does the engine know the split of a floor or ceiling", static game => EngineSpec.Of(game).Sectors.HasTriangles);
        table.Ask("does the collision hold a diagonal step of another height at its two ends", static game => EngineSpec.Of(game).Sectors.HasUnevenDiagonalSteps);
        table.Ask("does the collision hold a diagonal step whose halves cross", static game => EngineSpec.Of(game).Sectors.HasCrossingDiagonalSteps);
        table.Ask("can the engine miss a step whose halves cross in the middle", static game => EngineSpec.Of(game).Sectors.MissesStepsThatCrossInTheMiddle);
        table.Ask("is the diagonal X = Z of a floor in the triangle at the higher X", static game => EngineSpec.Of(game).Sectors.HasDiagonalXEqualsZAtHighX);
        table.Ask("smallest step of a height, in units", static game => EngineSpec.Of(game).Sectors.HeightGrain);
        table.Ask("is a floor at half a click reported", static game =>
        {
            RoomBuilder room = RoomIn(game).Floor(new RectangleInt2(2, 2, 2, 2), 128);
            return new WholeClicksCheck().Run(room.Room.Level).Any();
        });
        table.Ask("does Lara slide in quicksand", static game => EngineSpec.Of(game).Sectors.HasSlidesInQuicksand);
        table.Ask("does the engine let Lara crawl", static game => EngineSpec.Of(game).Lara.CanCrawl);
        table.Ask("does a flip map turn all rooms", static game => EngineSpec.Of(game).Rooms.FlipsAllRooms(new LevelSettings { GameVersion = game }));
        table.Ask("are there ropes and poles to jump off", static game => EngineSpec.Of(game).Lara.HasRopesAndPoles);
        table.Ask("can Lara crawl", static game => MovementProfile.Default.ForGame(game).CanCrawl);
        table.Ask("lowest passage that Lara gets through, in units", static game => MovementProfile.Default.ForGame(game).LeastHeight);

        table.Section("Slides: the smallest rise over one sector, in units, that counts as a slide");
        table.Ask("asked of the surface of a sector", static game => SmallestSlide(game, static (room, _) => room.Sectors[1, 1].Floor.HasSlope(room.Level.Settings.Engine.Sectors.SlideRule)));
        table.Ask("asked of the shape that Lara collides with", static game => SmallestSlide(game, static (room, _) => MovementRules.IsSlope(new RoomCell(room, 1, 1))));
        table.Ask("asked of a triangle of the floor", static game => SmallestSlide(game, static (room, _) => SurfaceTriangles.Of(room, 1, 1, floor: true)!.First.IsSteep));
        table.Ask("asked by the mark for illegal slopes, against a wall", static game => SmallestSlide(game, static (room, _) => IllegalSlopes.IsAt(room, 1, 1)));
        table.Ask("asked of the direction of a slide", static game => SmallestSlide(game, static (room, _)
            => SlideDirections.OfFloor(room, new VectorInt2(1, 1)).Any(static direction => direction != Direction.None)));

        table.Section("Tiles: footsteps and bump maps");
        table.Ask("can a tile have a footstep sound", static game => EngineSpec.Of(game).Textures.HasFootStepSounds);
        table.Ask("last footstep sound offered", static game => EngineSpec.Of(game).Textures.FootStepSounds[^1]);
        table.Ask("how many names of footstep sounds are offered", static game => TextureFootStep.GetNames(game).Count);
        table.Ask("can a tile have a bump map", static game => EngineSpec.Of(game).Textures.HasBumpMaps);
    }

    private static int? SmallestSlide(TRVersion.Game game, Func<Room, int, bool> slides)
    {
        RoomBuilder room = RoomIn(game, 3, 3);

        for (int rise = 0; rise <= 2048; rise++)
        {
            room.FloorCorners(1, 1, 0, rise, rise, 0);

            if (slides(room.Room, rise))
                return rise;
        }

        return null;
    }

    // Rooms of one sector on top of each other in pairs, of which the last ones are joined by a floor portal.
    private static Level StackedRooms(TRVersion.Game game, int count, int joined)
    {
        var builder = new LevelBuilder(game);

        for (int slot = 0; slot < count; slot += 2)
        {
            RoomBuilder below = builder.AddRoom("Below " + slot, 3, 3, new VectorInt3(slot % 64 * 4, 0, slot / 64 * 4), slot, ceiling: 1024);
            RoomBuilder above = builder.AddRoom("Above " + slot, 3, 3, new VectorInt3(slot % 64 * 4, 1024, slot / 64 * 4), slot + 1, ceiling: 1024);

            if (slot >= count - joined)
                _ = above.Portal(new RectangleInt2(1, 1, 1, 1), PortalDirection.Floor, below.Room);
        }

        return builder.Level;
    }

    private static int? FewestRoomsInAnotherOrder(TRVersion.Game game, bool rearrange)
    {
        Level level = StackedRooms(game, 258, joined: 2);
        level.Settings.RearrangeVerticalRooms = rearrange;

        int? fewest = null;

        // The rooms are taken away from the front, so the joined ones stay the last.
        for (int count = 258; count > 253 && !ReferenceEquals(level.GetRearrangedRooms(), level.Rooms); count--)
        {
            fewest = count;
            level.Rooms[258 - count] = null;
        }

        return fewest;
    }

    private static int? FewestJoinedRoomsWarnedAbout(TRVersion.Game game)
    {
        Level level = StackedRooms(game, 258, joined: 258);
        int? fewest = null;

        for (int count = 258; count > 253 && WarningsAboutJoinedRooms(game, level) is not null; count -= 2)
        {
            fewest = count;

            // Rooms that are not joined take the place of a pair, so the number of rooms stays the same.
            int slot = 258 - count;
            level.Rooms[slot + 1].RemoveObject(level, level.Rooms[slot + 1].Portals.Single());
        }

        return fewest;
    }

    private static string? WarningsAboutJoinedRooms(TRVersion.Game game, Level level)
    {
        var reporter = new CollectingProgressReporter();
        _ = level.GetRearrangedRooms(reporter);
        return reporter.Warnings.Count == 0 ? null : string.Join(" ", reporter.Warnings);
    }
}
