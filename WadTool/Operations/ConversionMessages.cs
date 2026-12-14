#nullable enable

namespace WadTool.Operations;

/// <summary>The messages that tell the user what a conversion of the selected objects did. The operations of <see cref="WadActions"/> and the reporter of the commands show the same texts.</summary>
internal static class ConversionMessages
{
    /// <summary>The message after a change of the lighting type.</summary>
    /// <param name="meshes">The number of meshes that were changed.</param>
    /// <returns>The text.</returns>
    public static string Lighting(int meshes)
    {
        if (meshes == 0)
            return "All selected objects already have specified lighting type.\nNothing was done.";

        return meshes + " mesh" + (meshes > 1 ? "es were" : " was") + " converted to specified light model.";
    }

    /// <summary>The message after a change of the texture mapping mode.</summary>
    /// <param name="meshes">The number of meshes that were converted.</param>
    /// <param name="uvMapped"><see langword="true"/> for UV-mapped textures, <see langword="false"/> for tiled textures.</param>
    /// <returns>The text.</returns>
    public static string UvMapping(int meshes, bool uvMapped)
    {
        if (meshes == 0)
            return "There was no mesh data in selected objects.\nNothing was done.";

        return meshes + " mesh" + (meshes > 1 ? "es were" : " was") + " converted to " + (uvMapped ? "UV-mapped" : "tiled") + " texture mapping mode.";
    }

    /// <summary>The message after the consolidation of textures.</summary>
    /// <param name="objects">The number of objects that were packed.</param>
    /// <returns>The text.</returns>
    public static string Consolidation(int objects)
    {
        if (objects == 0)
            return "There was no packable mesh data in selected objects.\nNothing was done.";

        return objects + " object" + (objects > 1 ? "s were" : " was") + " consolidated into shared texture pages.";
    }
}
