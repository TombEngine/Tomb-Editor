#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Engines;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.WadValidation;

/// <summary>
/// The checks of a mesh for <see cref="WadValidator"/>, the ones that the mesh conversion of the level compilers makes: the lighting data that it recalculates or replaces, the shine
/// that the classic games cannot show, and the faces whose texture the classic texture packer leaves out.
/// </summary>
internal static class WadMeshChecks
{
    /// <summary>Checks one mesh of an object.</summary>
    /// <param name="mesh">The mesh, or <see langword="null"/> for a bone without one.</param>
    /// <param name="id">The object.</param>
    /// <param name="bone">The bone whose mesh it is, or <see langword="null"/> for the mesh of a static.</param>
    /// <param name="version">The game version of the wad.</param>
    /// <param name="problems">The list that the problems are added to.</param>
    public static void Check(WadMesh? mesh, IWadObjectId id, int? bone, TRVersion.Game version, List<WadProblem> problems)
    {
        if (mesh is null)
            return;

        string name = bone is { } index ? "The mesh of bone " + index : "The mesh";

        CheckLighting(mesh, id, bone, name, version, problems);

        EngineSpec engine = EngineSpec.OfOrUnknown(version);
        bool losesShine = engine.Wads.HasMeshLightingTypes && mesh.LightingType != WadMeshLightingType.Normals;
        bool hasSmallPages = engine.Textures.PageLimit is null;

        List<int> shiny = [];
        List<int> tooLarge = [];

        for (int face = 0; face < mesh.Polys.Count; face++)
        {
            var polygon = mesh.Polys[face];

            if (losesShine && polygon.ShineStrength > 0)
                shiny.Add(face);

            if (hasSmallPages && IsTextureTooLarge(polygon))
                tooLarge.Add(face);
        }

        if (shiny.Count > 0)
        {
            problems.Add(new WadProblem(
                WadProblemSeverity.Warning,
                WadProblemKind.ShineOnVertexColors,
                id,
                name + " is lit by its vertex colors and " + shiny.Count + " of its faces are shiny; " + version + " shows shine only on a mesh lit by its normals, so the level "
                + "compiler ignores it.")
            {
                Bone = bone,
                Faces = shiny
            });
        }

        if (tooLarge.Count > 0)
        {
            problems.Add(new WadProblem(
                WadProblemSeverity.Error,
                WadProblemKind.FaceTextureTooLarge,
                id,
                name + " has " + tooLarge.Count + " faces whose texture spans more than " + WadValidator.ClassicTexturePageSize + " pixels, a texture page of " + version
                + "; the level compiler leaves their textures out.")
            {
                Bone = bone,
                Faces = tooLarge
            });
        }
    }

    // The conditions of the mesh conversion of each compiler: the classic one recalculates the normals of a mesh lit by normals that has none and lights a mesh flat when its vertex
    // colors do not match its vertices; the TombEngine one recalculates normals whenever they do not match the vertices.
    private static void CheckLighting(WadMesh mesh, IWadObjectId id, int? bone, string name, TRVersion.Game version, List<WadProblem> problems)
    {
        bool hasLightingTypes = EngineSpec.OfOrUnknown(version).Wads.HasMeshLightingTypes;
        bool lacksNormals = hasLightingTypes ? mesh.LightingType == WadMeshLightingType.Normals && mesh.VertexNormals.Count == 0 : !mesh.HasNormals;

        if (lacksNormals)
        {
            problems.Add(new WadProblem(
                WadProblemSeverity.Warning,
                WadProblemKind.MeshWithoutNormals,
                id,
                name + " has " + mesh.VertexNormals.Count + " normals for " + mesh.VertexPositions.Count + " vertices; the level compiler calculates them again.")
            {
                Bone = bone
            });
        }

        if (hasLightingTypes && mesh.LightingType != WadMeshLightingType.Normals && !mesh.HasColors)
        {
            problems.Add(new WadProblem(
                WadProblemSeverity.Warning,
                WadProblemKind.MeshWithoutVertexColors,
                id,
                name + " is lit by its vertex colors but has " + mesh.VertexColors.Count + " colors for " + mesh.VertexPositions.Count + " vertices; the level compiler lights it flat.")
            {
                Bone = bone
            });
        }
    }

    // The texture as the classic compiler hands it to its texture packer: clamped to its image, then refused when it spans more than a page.
    private static bool IsTextureTooLarge(WadPolygon polygon)
    {
        var texture = polygon.Texture;

        texture.ClampToBounds();

        return polygon.IsTriangle
            ? texture.AreTriangleCoordsOutOfBounds(WadValidator.ClassicTexturePageSize)
            : texture.AreQuadCoordsOutOfBounds(WadValidator.ClassicTexturePageSize);
    }
}
