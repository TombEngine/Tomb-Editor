using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>Finds the objects that the level cannot show because their model is missing.</summary>
public static class MissingObjects
{
    /// <summary>Gets the moveables and the static meshes of a room that no wad of the level has, and the imported geometries without a model.</summary>
    /// <param name="level">The level.</param>
    /// <param name="room">The room.</param>
    /// <returns>The objects, in the order of the room.</returns>
    public static IEnumerable<PositionBasedObjectInstance> Of(Level level, Room room)
        => room.Objects.Where(instance => instance switch
        {
            ImportedGeometryInstance geometry => geometry.Model is null,
            MoveableInstance moveable => level.Settings.WadTryGetMoveable(moveable.WadObjectId) is null,
            StaticInstance staticMesh => level.Settings.WadTryGetStatic(staticMesh.WadObjectId) is null,
            _ => false
        });
}
