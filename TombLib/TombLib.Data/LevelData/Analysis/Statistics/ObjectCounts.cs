#nullable enable

using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Analysis.Statistics;

/// <summary>
/// The objects of a room or of a level that count against the limits of the engines, counted as the statistics bar of the editor shows them.
/// </summary>
/// <remarks>
/// AI objects do not count as moveables, lights that are switched off are not counted, and a flyby camera is not a camera.
/// </remarks>
/// <param name="Moveables">The moveables that are no AI objects.</param>
/// <param name="Statics">The static meshes.</param>
/// <param name="Triggers">The triggers.</param>
/// <param name="Lights">The lights that are switched on.</param>
/// <param name="DynamicLights">The lights that are switched on, are no effect lights and light moveables: the ones that the engine lights moveables with.</param>
/// <param name="Cameras">The cameras.</param>
/// <param name="Flybys">The flyby cameras.</param>
public sealed record ObjectCounts(int Moveables, int Statics, int Triggers, int Lights, int DynamicLights, int Cameras, int Flybys)
{
    /// <summary>Gets the counts of a room or a level without objects.</summary>
    public static ObjectCounts None { get; } = new(0, 0, 0, 0, 0, 0, 0);

    /// <summary>Counts the objects of a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="game">The game version of the level, which tells which moveables are AI objects.</param>
    /// <returns>The counts.</returns>
    public static ObjectCounts Of(Room room, TRVersion.Game game)
    {
        int moveables = 0, statics = 0, lights = 0, dynamicLights = 0, cameras = 0, flybys = 0;

        foreach (PositionBasedObjectInstance instance in room.Objects)
        {
            switch (instance)
            {
                case MoveableInstance moveable when !TrCatalog.IsMoveableAI(game, moveable.WadObjectId.TypeId):
                    moveables++;
                    break;

                case StaticInstance:
                    statics++;
                    break;

                case LightInstance { Enabled: true } light:
                    lights++;

                    if (light.Type != LightType.Effect && light.IsDynamicallyUsed)
                        dynamicLights++;

                    break;

                case CameraInstance:
                    cameras++;
                    break;

                case FlybyCameraInstance:
                    flybys++;
                    break;
            }
        }

        return new ObjectCounts(moveables, statics, CountTriggers(room), lights, dynamicLights, cameras, flybys);
    }

    // A trigger is in every sector of its area, so it counts in the first one. This looks at every sector of a level, so it gathers nothing.
    private static int CountTriggers(Room room)
    {
        int triggers = 0;

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                foreach (TriggerInstance trigger in room.Sectors[x, z].Triggers)
                {
                    if (trigger.Area.X0 == x && trigger.Area.Y0 == z)
                        triggers++;
                }
            }
        }

        return triggers;
    }

    /// <summary>Adds the counts of two rooms.</summary>
    /// <param name="first">The counts of the first room.</param>
    /// <param name="second">The counts of the second room.</param>
    /// <returns>The counts of both.</returns>
    public static ObjectCounts operator +(ObjectCounts first, ObjectCounts second) => new(
        first.Moveables + second.Moveables,
        first.Statics + second.Statics,
        first.Triggers + second.Triggers,
        first.Lights + second.Lights,
        first.DynamicLights + second.DynamicLights,
        first.Cameras + second.Cameras,
        first.Flybys + second.Flybys);
}
