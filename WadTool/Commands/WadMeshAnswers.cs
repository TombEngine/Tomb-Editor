#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.Commands;

/// <summary>Turns the faces and the vertices of a mesh into the answers of <c>mesh.getFaces</c> and <c>mesh.getVertices</c>.</summary>
internal static class WadMeshAnswers
{
    /// <summary>Describes a page of the faces of a mesh that match the filters.</summary>
    /// <param name="area">The wad of the object.</param>
    /// <param name="wadObject">The object, whose texture list the texture indices belong to.</param>
    /// <param name="mesh">The mesh.</param>
    /// <param name="arguments">The filters and the page.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ArgumentException">A filter is not valid.</exception>
    public static FacePage DescribeFaces(WadArea area, IWadObject wadObject, WadMesh mesh, GetFacesArguments arguments)
    {
        var textures = WadObjectEdits.GetTextures(wadObject);
        var indices = textures.Select(static (entry, index) => (entry.Texture, index)).ToDictionary(static pair => pair.Texture, static pair => pair.index, ReferenceEqualityComparer.Instance);

        if (arguments.Texture is { } texture && (texture < 0 || texture >= textures.Count))
            throw new ArgumentException("The object has no texture " + texture + "; textures.list gives its " + textures.Count + " textures.");

        int[] matches = [.. Enumerable.Range(0, mesh.Polys.Count).Where(index => Matches(mesh, mesh.Polys[index], arguments, IndexOf(mesh.Polys[index])))];
        var (page, remaining) = AnswerPage.Take(matches, arguments.Offset, arguments.Limit);

        return new FacePage(
            WadAnswers.NameOf(area),
            WadMeshEdits.Fingerprint(mesh),
            WadObjectEdits.TextureFingerprint(textures),
            [.. page.Select(index => DescribeFace(mesh, index, IndexOf(mesh.Polys[index])))],
            mesh.Polys.Count,
            matches.Length,
            arguments.Offset,
            remaining);

        int? IndexOf(WadPolygon face)
            => face.Texture.Texture is { } image && indices.TryGetValue(image, out int index) ? index : null;
    }

    /// <summary>Describes a page of the vertices of a mesh that match the filters.</summary>
    /// <param name="area">The wad of the object.</param>
    /// <param name="mesh">The mesh.</param>
    /// <param name="arguments">The filters and the page.</param>
    /// <returns>The answer.</returns>
    public static VertexPage DescribeVertices(WadArea area, WadMesh mesh, GetVerticesArguments arguments)
    {
        int[] matches = [.. Enumerable.Range(0, mesh.VertexPositions.Count).Where(index
            => (arguments.Within is null || Contains(arguments.Within, mesh.VertexPositions[index]))
                && (arguments.WeightedTo is not { } bone || DescribeWeights(mesh, index).Any(weight => weight.Bone == bone)))];

        var (page, remaining) = AnswerPage.Take(matches, arguments.Offset, arguments.Limit);

        return new VertexPage(
            WadAnswers.NameOf(area),
            WadMeshEdits.Fingerprint(mesh),
            [.. page.Select(index => DescribeVertex(mesh, index))],
            mesh.VertexPositions.Count,
            matches.Length,
            arguments.Offset,
            remaining);
    }

    private static bool Matches(WadMesh mesh, WadPolygon face, GetFacesArguments arguments, int? texture)
        => (arguments.Texture is null || arguments.Texture == texture)
            && (arguments.BlendMode is null || arguments.BlendMode == face.Texture.BlendMode)
            && (arguments.DoubleSided is null || arguments.DoubleSided == face.Texture.DoubleSided)
            && (arguments.Shiny is null || arguments.Shiny == (face.ShineStrength > 0))
            && (arguments.Within is null || VerticesOf(face).All(vertex => Contains(arguments.Within, mesh.VertexPositions[vertex])));

    private static FaceInfo DescribeFace(WadMesh mesh, int index, int? texture)
    {
        var face = mesh.Polys[index];
        int[] vertices = VerticesOf(face);
        Vector3[] positions = [.. vertices.Select(vertex => mesh.VertexPositions[vertex])];
        Vector2[] corners = [face.Texture.TexCoord0, face.Texture.TexCoord1, face.Texture.TexCoord2, face.Texture.TexCoord3];
        var normal = Vector3.Cross(positions[1] - positions[0], positions[2] - positions[0]);

        return new FaceInfo(
            index,
            vertices,
            texture,
            [.. corners.Take(vertices.Length).Select(static corner => new TextureCorner(corner.X, corner.Y))],
            face.Texture.DoubleSided,
            face.Texture.BlendMode,
            face.ShineStrength,
            ToPoint(positions.Aggregate(static (sum, position) => sum + position) / positions.Length),
            ToPoint(normal.LengthSquared() > 0.0f ? Vector3.Normalize(normal) : Vector3.Zero));
    }

    private static VertexInfo DescribeVertex(WadMesh mesh, int index)
        => new(
            index,
            ToPoint(mesh.VertexPositions[index]),
            mesh.HasNormals && float.IsFinite(mesh.VertexNormals[index].LengthSquared()) ? ToPoint(mesh.VertexNormals[index]) : null,
            mesh.HasColors ? new ShadeValue(mesh.VertexColors[index].X, mesh.VertexColors[index].Y, mesh.VertexColors[index].Z) : null,
            mesh.HasAttributes ? mesh.VertexAttributes[index].Glow : 0,
            mesh.HasAttributes ? mesh.VertexAttributes[index].Move : 0,
            DescribeWeights(mesh, index));

    private static IReadOnlyList<BoneWeight> DescribeWeights(WadMesh mesh, int index)
    {
        if (!mesh.HasWeights)
            return [];

        var weight = mesh.VertexWeights[index];

        return [.. weight.Index.Zip(weight.Weight, static (bone, value) => new BoneWeight(bone, value)).Where(static entry => entry.Weight > 0.0f)];
    }

    private static int[] VerticesOf(WadPolygon face)
        => face.IsTriangle ? [face.Index0, face.Index1, face.Index2] : [face.Index0, face.Index1, face.Index2, face.Index3];

    private static bool Contains(BoxValue box, Vector3 position)
        => position.X >= box.MinX && position.X <= box.MaxX && position.Y >= box.MinY && position.Y <= box.MaxY && position.Z >= box.MinZ && position.Z <= box.MaxZ;

    private static PointValue ToPoint(Vector3 value)
        => new(value.X, value.Y, value.Z);
}
