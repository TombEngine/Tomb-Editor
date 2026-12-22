using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Wad;

namespace TombLib.Tests.LevelData;

// What the ways of the enemies and the views of the editors take from the engine.
public partial class EngineRulesGoldenTests
{
    private static void AskAboutEnemies(EngineTable table)
    {
        EnemyZone[] zones = Enum.GetValues<EnemyZone>();

        table.Section("Ways of the enemies");
        table.Ask("kinds of enemies that the view of the ways knows", static game =>
        {
            Level level = CompileLevels.Build(static builder => builder.AddRoom(Place, 4, 4), game);
            return PathfindingPreview.Build(level).Zones;
        });
        table.Ask("does a monkey swing join boxes, asked by the compiler", static game => PathfindingRules.ForGame(game).SupportsMonkeySwings);
        table.Ask("does a jump join boxes, asked by the compiler", static game => PathfindingRules.ForGame(game).SupportsJumps);
        table.Ask("do the text about humans and the compiler agree about monkey swings", static game
            => EnemyZoneNotes.Rule(game, EnemyZone.Human).Contains("monkey swing", StringComparison.Ordinal) == PathfindingRules.ForGame(game).SupportsMonkeySwings);
        table.Ask("what a steep floor is in a dry room", static game => PathfindingRules.ForGame(game).OnSteepFloor(underwater: false, waterRoom: false));
        table.Ask("what a steep floor is in a water room, above the water", static game => PathfindingRules.ForGame(game).OnSteepFloor(underwater: false, waterRoom: true));
        table.Ask("what a steep floor is under water, in a water room", static game => PathfindingRules.ForGame(game).OnSteepFloor(underwater: true, waterRoom: true));
        table.Ask("what a steep floor is under water, from a dry room", static game => PathfindingRules.ForGame(game).OnSteepFloor(underwater: true, waterRoom: false));
        table.Ask("most boxes", static game => PathfindingRules.ForGame(game).BoxLimit);
        table.Ask("most overlaps of boxes", static game => PathfindingRules.ForGame(game).OverlapLimit);
        table.AskEach("how the engine searches: {0}", zones, static (game, zone) => EnemySearches.Of(game, zone));
        table.AskEach("text about the rule: {0}", zones, static (game, zone) => EnemyZoneNotes.Rule(game, zone));
        table.AskEach("text about the engine: {0}", zones, static (game, zone) => EnemyZoneNotes.Engine(game, zone));
    }

    private static void AskAboutViews(EngineTable table)
    {
        table.Section("Views");
        table.Ask("smallest rise over one sector, in units, that gets the arrow of a slide", static game => SmallestMarkedRise(game, slides: true));
        table.Ask("smallest rise over one sector, in units, against a wall, that gets the mark of an illegal slope", static game => SmallestMarkedRise(game, slides: false));
        table.Ask("does a portal that is a mirror get its own color on the map", static game =>
        {
            RoomBuilder room = new LevelBuilder(game).AddRoom(Place, 4, 4);
            RoomBuilder below = new LevelBuilder(game).AddRoom("Below", 4, 4);

            room.Portal(new RectangleInt2(1, 1, 1, 1), PortalDirection.Floor, below.Room).Effect = PortalEffectType.ClassicMirror;

            ColorScheme scheme = SectorColoringInfo.Default.SectorColorScheme;
            return SectorColoringInfo.Default.GetColors(scheme, room.Room, 1, 1, probeThroughPortals: false)?.Any(color => color.Color == scheme.ColorPortalEffect) ?? false;
        });
        table.Ask("slots that are drawn with the meshes of another slot", static game =>
        {
            LevelSettings settings = SettingsOf(game);
            var wad = new Wad2 { GameVersion = game };
            WadMesh mesh = WadFixture.Mesh("Dummy", 4, WadFixture.CheckerTexture(32, 32), 1, WadMeshLightingType.Normals);

            // Objects of the same mesh twice, which the view takes for meshes without a use of their own.
            for (uint slot = 0; slot < 400; slot++)
            {
                var moveable = new WadMoveable(new WadMoveableId(slot));

                moveable.Bones.Add(new WadBone { Mesh = mesh });
                moveable.Bones.Add(new WadBone { Mesh = mesh });
                wad.Moveables.Add(moveable.Id, moveable);
            }

            settings.Wads.Add(InMemoryWad.Create(wad));

            return wad.Moveables.Values.Where(moveable => !ReferenceEquals(WadObjectRenderHelper.GetRenderObject(moveable, settings), moveable)).Select(static moveable => moveable.Id.TypeId);
        });
    }

    private static int? SmallestMarkedRise(TRVersion.Game game, bool slides)
    {
        RoomBuilder room = new LevelBuilder(game).AddRoom(Place, 3, 3);
        var textures = new SectorTextureDefault { DrawSlideDirections = slides, DrawIllegalSlopes = !slides };

        for (int rise = 0; rise <= 1024; rise++)
        {
            room.FloorCorners(1, 1, 0, rise, rise, 0);

            if (textures.Get(room.Room, 1, 1, SectorFace.Floor).SectorTexture != SectorTexture.None || textures.Get(room.Room, 1, 1, SectorFace.Floor_Triangle2).SectorTexture != SectorTexture.None)
                return rise;
        }

        return null;
    }
}
