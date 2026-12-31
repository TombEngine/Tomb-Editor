using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// What the level and wad model answers about the engines, a line per question and a column per engine, as one golden table. It holds what the code says, right or wrong, so a rule
/// that moves to another place or gets another shape cannot change its answer unseen.
/// </summary>
[TestClass]
public partial class EngineRulesGoldenTests
{
    private const uint SomeMoveable = 35;
    private const uint SomeStatic = 5;

    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Data.Tests", "LevelData", "Goldens");

    [TestMethod]
    public void TheAnswersAboutTheEngines_StayAsTheyAre()
    {
        CatalogSetup.EnsureLoaded();
        NgCatalogLoader.EnsureLoaded();

        var table = new EngineTable();

        AskAboutVersions(table);
        AskAboutLevelOptions(table);
        AskAboutRooms(table);
        AskAboutSectors(table);
        AskAboutTriggers(table);
        AskAboutObjects(table);
        AskAboutSavedLevels(table);
        AskAboutCameras(table);
        AskAboutLights(table);
        AskAboutTextures(table);
        AskAboutSounds(table);
        AskAboutWads(table);
        AskAboutPlayability(table);
        AskAboutLimits(table);

        table.Verify(s_goldens, "EngineRules");
    }

    private static LevelSettings SettingsOf(TRVersion.Game game, Action<LevelSettings>? change = null)
    {
        var settings = new LevelSettings { GameVersion = game };
        change?.Invoke(settings);
        return settings;
    }

    private static RoomBuilder RoomIn(TRVersion.Game game, int sizeX = 5, int sizeZ = 5)
        => new LevelBuilder(game).AddRoom("Room", sizeX, sizeZ);

    private static T Placed<T>(TRVersion.Game game, T instance) where T : ObjectInstance
        => RoomIn(game).Add(instance);

    private static MoveableInstance MoveableOf(uint id)
        => new() { WadObjectId = new WadMoveableId(id) };

    private static StaticInstance StaticOf(uint id)
        => new() { WadObjectId = new WadStaticId(id) };

    // The slot of a game that stands for a slot of Tomb Engine, found by the name of the latter.
    private static uint? SlotLike(TRVersion.Game game, string tombEngineName)
    {
        // The catalog of TR2 does not name a Tomb Engine slot for Lara, who is the first moveable everywhere.
        if (tombEngineName == "LARA")
            return WadMoveableId.Lara.TypeId;

        foreach (uint id in TrCatalog.GetAllMoveables(game).Keys.Order())
        {
            string name = TombLib.LevelData.Analysis.Placeables.PlaceableCategories.TombEngineSlotOf(game, id) ?? TrCatalog.GetMoveableName(game, id);

            if (name == tombEngineName)
                return id;
        }

        return null;
    }
}
