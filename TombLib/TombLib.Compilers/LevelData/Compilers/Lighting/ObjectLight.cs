#nullable enable

using System.Numerics;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// The light of each vertex of the objects that a compiler makes a part of their room, where 1.0 shows a texture as it is: static meshes that are merged, and imported geometry. The
/// compilers scale it to the color range of their format.
/// </summary>
internal static class ObjectLight
{
    /// <summary>Gives the light of a vertex of imported geometry by its lighting model.</summary>
    /// <param name="room">The room of the geometry.</param>
    /// <param name="geometry">The geometry.</param>
    /// <param name="vertexColor">The color of the vertex in the file of the model.</param>
    /// <param name="position">The position of the vertex in the room, in world units with Y up.</param>
    /// <param name="normal">The normal of the vertex.</param>
    public static Vector3 OfImported(Room room, ImportedGeometryInstance geometry, Vector3 vertexColor, Vector3 position, Vector3 normal) => geometry.LightingModel switch
    {
        ImportedGeometryLightingModel.VertexColors => vertexColor * geometry.Color,
        ImportedGeometryLightingModel.CalculateFromLightsInRoom => WithRoomLights(room, position, normal, forImportedGeometry: true, room.Properties.AmbientLight * geometry.Color * 128),
        ImportedGeometryLightingModel.TintAsAmbient => geometry.Color,
        _ => room.Properties.AmbientLight * geometry.Color
    };

    /// <summary>Gives the light of a vertex of a merged static mesh in the classic formats, where the shade and the color of the static mesh change the light of the room lights too.</summary>
    /// <param name="room">The room of the static mesh.</param>
    /// <param name="instance">The static mesh.</param>
    /// <param name="merge">How the static mesh is merged.</param>
    /// <param name="shade">The shade of the vertex (<see cref="ShadeOfClassicStatic"/>).</param>
    /// <param name="position">The position of the vertex in the room, in world units with Y up.</param>
    /// <param name="normal">The normal of the vertex.</param>
    public static Vector3 OfClassicStatic(Room room, StaticInstance instance, AutoStaticMeshMergeEntry merge, float shade, Vector3 position, Vector3 normal)
    {
        if (merge.TintAsAmbient)
            return WithRoomLights(room, position, normal, forImportedGeometry: false, instance.Color * 128) * shade;

        Vector3 light = WithRoomLights(room, position, normal, forImportedGeometry: false, room.Properties.AmbientLight * 128);
        light *= shade;
        light *= instance.Color;
        return light;
    }

    /// <summary>Gives the light of a vertex of a merged static mesh in the TombEngine format, where the shade and the color of the static mesh change the ambient light only.</summary>
    /// <param name="room">The room of the static mesh.</param>
    /// <param name="instance">The static mesh.</param>
    /// <param name="merge">How the static mesh is merged.</param>
    /// <param name="shade">The shade of the vertex (<see cref="ShadeOfTombEngineStatic"/>).</param>
    /// <param name="position">The position of the vertex in the room, in world units with Y up.</param>
    /// <param name="normal">The normal of the vertex.</param>
    public static Vector3 OfTombEngineStatic(Room room, StaticInstance instance, AutoStaticMeshMergeEntry merge, Vector3 shade, Vector3 position, Vector3 normal)
    {
        Vector3 ambient = merge.TintAsAmbient ? instance.Color * shade : instance.Color * room.Properties.AmbientLight * shade;
        return WithRoomLights(room, position, normal, forImportedGeometry: false, ambient * 128);
    }

    /// <summary>Gives the brightness that the vertex color of a mesh gives a vertex of a merged static mesh in the classic formats.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="vertex">The number of the vertex.</param>
    /// <param name="merge">How the static mesh is merged.</param>
    /// <param name="hasVertexEffects">Whether the rooms of the engine have vertex effects, which the shades can stand for.</param>
    public static float ShadeOfClassicStatic(WadMesh mesh, int vertex, AutoStaticMeshMergeEntry merge, bool hasVertexEffects)
    {
        bool isEffect = merge.InterpretShadesAsEffect && hasVertexEffects;
        return !isEffect && !merge.ClearShades && vertex < mesh.VertexColors.Count ? mesh.VertexColors[vertex].GetLuma() : 1.0f;
    }

    /// <summary>Gives the color that the vertex color of a mesh gives a vertex of a merged static mesh in the TombEngine format.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="vertex">The number of the vertex.</param>
    /// <param name="merge">How the static mesh is merged.</param>
    public static Vector3 ShadeOfTombEngineStatic(WadMesh mesh, int vertex, AutoStaticMeshMergeEntry merge)
        => !merge.InterpretShadesAsEffect && !merge.ClearShades && mesh.HasColors ? mesh.VertexColors[vertex] : Vector3.One;

    private static Vector3 WithRoomLights(Room room, Vector3 position, Vector3 normal, bool forImportedGeometry, Vector3 ambientColor)
        => MergedGeometryLight.Sum(room, position, normal, forImportedGeometry, ambientColor) * (1.0f / 128.0f);
}
