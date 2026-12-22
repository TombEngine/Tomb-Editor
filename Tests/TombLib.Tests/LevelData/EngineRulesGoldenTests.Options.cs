using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData;

// Which options of a level reach its file: the same small level is compiled with and without an option, and the two files are compared.
public partial class EngineRulesGoldenTests
{
    private const string Place = "Place";

    private static readonly Dictionary<string, Action<LevelSettings>> s_options = new(StringComparer.Ordinal)
    {
        ["nothing (the control)"] = static _ => { },
        ["the options QuickStart, ExtraBlendingModes and ExtraReverbPresets"] = static settings =>
        {
            settings.GameEnableQuickStartFeature ^= true;
            settings.GameEnableExtraBlendingModes = true;
            settings.GameEnableExtraReverbPresets = true;
        },
        ["the option AggressiveTexturePacking"] = static settings => settings.AgressiveTexturePacking = true,
        ["the option AggressiveFloordataPacking"] = static settings => settings.AgressiveFloordataPacking = true,
        ["the option Room32BitLighting"] = static settings => settings.Room32BitLighting = true,
        ["the options Tr5LaraType and Tr5WeatherType"] = static settings => (settings.Tr5LaraType, settings.Tr5WeatherType) = (Tr5LaraType.Catsuit, Tr5WeatherType.Rain),
        ["a font texture"] = static settings => settings.FontTextureFilePath = PictureFile(),
        ["a sky texture"] = static settings => settings.SkyTextureFilePath = PictureFile(),
        ["a texture of extra TR5 sprites"] = static settings => settings.Tr5ExtraSpritesFilePath = PictureFile()
    };

    private static void AskAboutOptions(EngineTable table, ProbeLevel plain)
    {
        // The fast mode does not dither.
        var full = new ProbeLevel(AddPlainRooms, static level => level.Settings.FastMode = false);

        table.Section("Compiled level: does the file change with");
        table.AskEach("{0}", s_options.Keys, (game, option) => IsChanged(game, plain, level => s_options[option](level.Settings)));
        table.Ask("the option Dither16BitTextures", game => IsChanged(game, full, static level => (level.Settings.FastMode, level.Settings.Dither16BitTextures) = (false, false)));

        // The textures of Tomb Engine are compressed by a library of Windows.
        table.Ask("the option CompressTextures, for the original games", game => game == TRVersion.Game.TombEngine ? null : IsChanged(game, plain, static level => level.Settings.CompressTextures = true));
    }

    private static bool IsChanged(TRVersion.Game game, ProbeLevel plain, Action<Level> change)
        => !new ProbeLevel(AddPlainRooms, change).For(game).Output.File.AsSpan().SequenceEqual(plain.For(game).Output.File);

    private static void AddPlainRooms(LevelBuilder builder)
    {
        RoomBuilder start = builder.AddRoom("Start", 6, 6);
        RoomBuilder place = builder.AddRoom(Place, 5, 5, new VectorInt3(10, 0, 0));

        // Sectors of the same floor data, so the packing of the floor data has something to do.
        start.Flags(new RectangleInt2(1, 1, 3, 1), SectorFlags.DeathFire);

        start.Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = Center(3, 3) });
        place.Add(LightOf(LightType.Point));
    }

    private static LightInstance LightOf(LightType type)
        => new(type) { Position = Center(1, 1, 2), Color = new Vector3(1.0f, 0.6f, 0.2f), Intensity = 0.8f };

    // A picture of the size of a texture page.
    private static string PictureFile()
    {
        string path = Path.Combine(s_pictureFolder, "picture.png");

        if (!File.Exists(path))
            TexturePictures.ColoredTiles(256, 256, 32, seed: 5).SaveToFile(path);

        return path;
    }
}
