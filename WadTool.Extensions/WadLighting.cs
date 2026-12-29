namespace WadTool.Extensions;

/// <summary>
/// The ways in which a mesh is lit, named by what the mesh has for it. A later version can add some.
/// </summary>
public enum WadLighting
{
    /// <summary>The mesh has a direction at each corner, and the lights around the object light it. WadTool calls it dynamic lighting.</summary>
    Normals,

    /// <summary>The mesh has a color of its own at each corner. WadTool calls it static lighting.</summary>
    VertexColors
}
