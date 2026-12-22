#nullable enable

namespace TombLib.LevelData.Analysis;

/// <summary>Tells which placed objects have nothing to show, because no loaded wad or no imported model has them.</summary>
public static class MissingObjects
{
    /// <summary>Tells whether an object is missing: a moveable or a static mesh that the wads of the level lack, or an imported geometry without a model.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <returns><see langword="true"/> when the object is missing.</returns>
    public static bool IsMissing(ObjectInstance instance, LevelSettings settings)
        => instance switch
        {
            ImportedGeometryInstance geometry => geometry.Model is null,
            MoveableInstance moveable => settings.WadTryGetMoveable(moveable.WadObjectId) is null,
            StaticInstance staticMesh => settings.WadTryGetStatic(staticMesh.WadObjectId) is null,
            _ => false
        };
}
