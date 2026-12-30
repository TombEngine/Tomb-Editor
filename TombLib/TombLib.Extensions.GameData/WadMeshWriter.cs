using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.SkeletonEditing;

namespace TombLib.Extensions.GameData;

/// <summary>
/// Makes meshes and pictures of a wad from the data of extensions, by the rules of the import of a 3D file. What the data has is kept as it is, so a mesh that was read and not changed is the same again.
/// </summary>
/// <remarks>It can be used on any thread. One instance makes one texture of each picture, however many faces and meshes show it.</remarks>
public sealed class WadMeshWriter
{
    private const int MaxShine = 63;
    private const int MaxAttribute = 63;

    // Strengths that add up to 1 as well as their numbers allow.
    private const float StrengthTolerance = 0.0001f;

    private readonly TextureArea _placeholder;
    private readonly int _pageSize;
    private readonly Dictionary<Hash, WadTexture> _textures;
    private readonly Dictionary<ExtensionPicture, WadTexture> _known = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Initializes a new instance of the <see cref="WadMeshWriter"/> class.
    /// </summary>
    /// <param name="placeholder">The texture for faces without one.</param>
    /// <param name="pageSize">The size of the largest picture that the faces of a mesh can share in the engine of the wad.</param>
    /// <param name="textures">The textures of the wad. A picture that is one of them does not go into the wad again, and keeps its file.</param>
    public WadMeshWriter(TextureArea placeholder, int pageSize, IEnumerable<WadTexture> textures)
    {
        _placeholder = placeholder.TextureIsUnavailable ? WadMesh.EmptyTextureArea : placeholder;
        _pageSize = pageSize;
        _textures = textures.DistinctBy(static texture => texture.Hash).ToDictionary(static texture => texture.Hash);
    }

    /// <summary>
    /// Makes a mesh.
    /// </summary>
    /// <param name="mesh">The data.</param>
    /// <returns>The mesh.</returns>
    /// <exception cref="ArgumentException">A wad cannot hold the mesh. The message says why.</exception>
    public WadMesh Create(ExtensionMesh mesh)
    {
        IReadOnlyList<MeshCorner> corners = mesh.Corners;

        var result = new WadMesh
        {
            Name = mesh.Name ?? string.Empty,
            Hidden = mesh.IsHidden,
            LightingType = mesh.IsLitByColors ? WadMeshLightingType.VertexColors : WadMeshLightingType.Normals,
            VertexPositions = [.. corners.Select(static corner => Require(corner.Position, "place"))],
            VertexNormals = GetAll(corners, static corner => corner.Normal, "direction"),
            VertexColors = GetAll(corners, static corner => corner.Color, "color"),
            VertexWeights = GetWeights(corners),
            Polys = [.. mesh.Faces.Select((face, i) => CreatePolygon(face, i, corners.Count))]
        };

        if (corners.Any(static corner => corner.Glow != 0 || corner.Move != 0))
            result.VertexAttributes = [.. corners.Select(static corner => new VertexAttributes { Glow = Math.Clamp(corner.Glow, 0, MaxAttribute), Move = Math.Clamp(corner.Move, 0, MaxAttribute) })];

        // The box of a mesh without corners has no numbers.
        if (corners.Count > 0)
        {
            result.BoundingBox = result.CalculateBoundingBox();
            result.BoundingSphere = result.CalculateBoundingSphere();
        }

        if (mesh.Sphere is { } sphere)
            result.BoundingSphere = float.IsFinite(sphere.Radius) ? new BoundingSphere(Require(sphere.Center, "sphere"), sphere.Radius) : throw new ArgumentException("The sphere of the mesh has no radius.");

        if (!result.HasNormals)
            result.CalculateNormals();

        return result;
    }

    /// <summary>
    /// Makes a picture for a wad.
    /// </summary>
    /// <param name="picture">The picture.</param>
    /// <returns>A copy, in the order of the colors of the program.</returns>
    public static ImageC CreateImage(ExtensionPicture picture)
    {
        byte[] pixels = picture.Pixels.ToArray();

        // Blue comes first in the picture of the program.
        for (int i = 0; i < pixels.Length; i += ImageC.PixelSize)
            (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);

        return ImageC.FromByteArray(pixels, picture.Width, picture.Height);
    }

    /// <summary>
    /// Gets the texture of a picture.
    /// </summary>
    /// <param name="picture">The picture.</param>
    /// <returns>The one of the wad when it has the picture already, or a new one.</returns>
    public WadTexture GetTexture(ExtensionPicture picture)
    {
        if (_known.TryGetValue(picture, out WadTexture? known))
            return known;

        var texture = new WadTexture(CreateImage(picture));

        if (!_textures.TryAdd(texture.Hash, texture))
            texture = _textures[texture.Hash];

        _known.Add(picture, texture);

        return texture;
    }

    // A wad mesh has directions and colors for all of its vertices or for none.
    private static List<Vector3> GetAll(IReadOnlyList<MeshCorner> corners, Func<MeshCorner, Vector3?> get, string name)
    {
        List<Vector3> values = [.. corners.Select(get).OfType<Vector3>().Select(value => Require(value, name))];

        return values.Count == 0 || values.Count == corners.Count ? values : throw new ArgumentException($"Only some of the corners have a {name}. Give one to all of them or to none.");
    }

    private static List<VertexWeight> GetWeights(IReadOnlyList<MeshCorner> corners)
    {
        List<VertexWeight> weights = [.. corners.Select(static corner => corner.Weights).OfType<IReadOnlyList<BoneWeight>>().Select(CreateWeight)];

        return weights.Count == 0 || weights.Count == corners.Count ? weights : throw new ArgumentException("Only some of the corners have bones that move them. Give a list to all of them or to none.");
    }

    private static VertexWeight CreateWeight(IReadOnlyList<BoneWeight> bones)
    {
        if (bones.Any(static bone => bone.Bone < 0 || !float.IsFinite(bone.Strength) || bone.Strength < 0.0f))
            throw new ArgumentException("A corner has a bone with a negative number or a strength that is no number from 0 to 1.");

        VertexWeight weight = BoneWeights.TakeStrongest(bones.Select(static bone => (bone.Bone, bone.Strength)));

        // Strengths that were right are kept to the last digit.
        if (bones.Count == weight.Weight.Count(static strength => strength > 0.0f) && MathF.Abs(bones.Sum(static bone => bone.Strength) - 1.0f) < StrengthTolerance)
        {
            for (int i = 0; i < bones.Count; i++)
                weight.Weight[i] = bones[i].Strength;
        }

        return weight;
    }

    private static Vector3 Require(Vector3 value, string name)
        => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) ? value : throw new ArgumentException($"A {name} of the mesh has something that is no number.");

    private WadPolygon CreatePolygon(MeshFace face, int index, int cornerCount)
    {
        var polygon = new WadPolygon
        {
            Shape = face.Corner4 is null ? WadPolygonShape.Triangle : WadPolygonShape.Quad,
            Index0 = face.Corner1,
            Index1 = face.Corner2,
            Index2 = face.Corner3,
            Index3 = face.Corner4 ?? 0,
            Texture = face.Texture is { } texture ? CreateTexture(texture, face.Corner4 is null, index) : _placeholder,
            ShineStrength = (byte)Math.Clamp(face.Shine, 0, MaxShine)
        };

        return polygon.HasValidIndices(cornerCount) ? polygon : throw new ArgumentException($"The face {index} has a corner that the mesh does not have.");
    }

    private TextureArea CreateTexture(MeshTexture texture, bool isTriangle, int face)
    {
        if (!Enum.TryParse(texture.Blend, out BlendMode blend) || blend.ToString() != texture.Blend)
            throw new ArgumentException($"The face {face} has the blend mode \"{texture.Blend}\", which does not exist.");

        var area = new TextureArea
        {
            Texture = GetTexture(texture.Picture),
            TexCoord0 = texture.Corner1,
            TexCoord1 = texture.Corner2,
            TexCoord2 = texture.Corner3,
            TexCoord3 = isTriangle ? texture.Corner3 : texture.Corner4,
            BlendMode = blend,
            DoubleSided = texture.IsDoubleSided
        };

        PictureArea part = texture.Area ?? default;

        if (!new[] { area.TexCoord0, area.TexCoord1, area.TexCoord2, area.TexCoord3, part.Start, part.End }.All(static corner => float.IsFinite(corner.X) && float.IsFinite(corner.Y)))
            throw new ArgumentException($"The face {face} has a place in its picture that is no number.");

        if (texture.Area is not null)
            area.ParentArea = new Rectangle2(part.Start, part.End).Intersect(new Rectangle2(0, 0, area.Texture.Image.Width, area.Texture.Image.Height));
        else
            area.SetParentArea(_pageSize);

        area.ClampToBounds();

        return area;
    }
}
