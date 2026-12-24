using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor.Lighting;

/// <summary>Finds the rooms whose lighting depends on an object.</summary>
public static class LitRooms
{
    /// <summary>Gets the room of a light, or the rooms of the lights of a group.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>Each room once; none for an object without a light.</returns>
    public static IEnumerable<Room> Of(ObjectInstance instance)
        => instance switch
        {
            ObjectGroup group => group.OfType<LightInstance>().Select(static light => light.Room).Distinct(),
            LightInstance light => [light.Room],
            _ => []
        };
}
