namespace WadTool.Extensions;

/// <summary>
/// The ways in which the game lights a mesh.
/// </summary>
public enum WadLighting
{
    /// <summary>The lights around the object light it.</summary>
    Dynamic,

    /// <summary>The mesh has a brightness of its own at each corner.</summary>
    Static
}
