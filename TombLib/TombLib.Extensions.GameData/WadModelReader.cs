using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.ModelFiles;
using TombLib.Wad.SkeletonEditing;

namespace TombLib.Extensions.GameData;

/// <summary>
/// Copies what an object of a wad looks like into the records of the extensions.
/// </summary>
public static class WadModelReader
{
    /// <summary>
    /// Reads an object in the background. The object is copied before this returns, so it can change meanwhile; its pictures never change, and they are what takes the time.
    /// </summary>
    /// <param name="content">The object: a moveable, a static mesh or a sprite sequence.</param>
    /// <param name="name">The name of its slot.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">It is no such object.</exception>
    public static Task<WadModel?> ReadAsync(IWadObject content, string name, CancellationToken cancellationToken)
    {
        IWadObject copy = content switch
        {
            WadMoveable moveable => moveable.Clone(),
            WadStatic wadStatic => wadStatic.Clone(),
            WadSpriteSequence sequence => sequence.Clone(),
            _ => throw CreateKindException(content)
        };

        return Task.Run<WadModel?>(() => Read(copy, name, cancellationToken), cancellationToken);
    }

    private static WadModel Read(IWadObject content, string name, CancellationToken cancellationToken)
    {
        var model = new WadModel(WadSlots.GetSlot(content.Id), name);
        var pictures = new Pictures(cancellationToken);

        return content switch
        {
            WadMoveable moveable => model with { Parts = [.. ReadBones(moveable, pictures)], Skin = moveable.Skin is { } skin ? ReadMesh(skin, pictures) : null },
            WadStatic wadStatic => model with { Parts = [new WadModelPart(ReadMesh(wadStatic.Mesh, pictures), Vector3.Zero)] },
            WadSpriteSequence sequence => model with { Sprites = [.. sequence.Sprites.Select(static sprite => sprite.Texture).OfType<WadTexture>().Select(pictures.Get)] },
            _ => throw CreateKindException(content)
        };
    }

    private static ArgumentException CreateKindException(IWadObject content)
        => new("The object is of a kind that a wad has no slots for.", nameof(content));

    /// <summary>Copies a picture.</summary>
    /// <param name="image">The picture.</param>
    /// <returns>The copy.</returns>
    public static ExtensionPicture ReadPicture(ImageC image)
        => ReadPicture(image, 0, 0, image.Width, image.Height);

    /// <summary>Copies a part of a picture.</summary>
    /// <param name="image">The picture.</param>
    /// <param name="x">The first column.</param>
    /// <param name="y">The first row.</param>
    /// <param name="width">The number of columns, which are all in the picture.</param>
    /// <param name="height">The number of rows.</param>
    /// <returns>The copy.</returns>
    public static ExtensionPicture ReadPicture(ImageC image, int x, int y, int width, int height)
    {
        ReadOnlySpan<byte> source = image.ToByteArray();
        byte[] pixels = new byte[width * height * ImageC.PixelSize];

        for (int row = 0; row < height; row++)
        {
            ReadOnlySpan<byte> from = source.Slice((((y + row) * image.Width) + x) * ImageC.PixelSize, width * ImageC.PixelSize);
            Span<byte> to = pixels.AsSpan(row * width * ImageC.PixelSize, from.Length);

            // Blue comes first in the picture of the program.
            for (int i = 0; i < from.Length; i += ImageC.PixelSize)
                (to[i], to[i + 1], to[i + 2], to[i + 3]) = (from[i + 2], from[i + 1], from[i], from[i + 3]);
        }

        return new ExtensionPicture(width, height, pixels);
    }

    /// <summary>Copies a mesh.</summary>
    /// <param name="mesh">The mesh, which nobody changes meanwhile.</param>
    /// <returns>The copy.</returns>
    public static ExtensionMesh ReadMesh(WadMesh mesh)
        => ReadMesh(mesh, new Pictures(CancellationToken.None));

    private static IEnumerable<WadModelPart> ReadBones(WadMoveable moveable, Pictures pictures)
    {
        IReadOnlyList<int?> parents = SkeletonEdits.GetParents([.. moveable.Bones.Select(static bone => bone.OpCode)]);
        IReadOnlyList<Matrix4x4> poses = MoveableSceneBuilder.GetTransforms(moveable, MoveableSceneBuilder.GetPose(moveable));
        var positions = new Vector3[moveable.Bones.Count];

        for (int i = 0; i < positions.Length; i++)
        {
            WadBone bone = moveable.Bones[i];

            if (i > 0)
                positions[i] = bone.Translation + (parents[i] is { } parent ? positions[parent] : Vector3.Zero);

            yield return new WadModelPart(ReadMesh(bone.Mesh, pictures), positions[i])
            {
                Bone = string.IsNullOrEmpty(bone.Name) ? null : bone.Name,
                Parent = parents[i],
                Pose = poses[i]
            };
        }
    }

    private static ExtensionMesh ReadMesh(WadMesh? mesh, Pictures pictures)
    {
        if (mesh is null)
            return new ExtensionMesh([], []);

        return new ExtensionMesh(
            [.. Enumerable.Range(0, mesh.VertexPositions.Count).Select(i => ReadCorner(mesh, i))],
            [.. mesh.Polys.Where(polygon => polygon.HasValidIndices(mesh.VertexPositions.Count)).Select(polygon => ReadFace(polygon, pictures))])
        {
            Name = string.IsNullOrEmpty(mesh.Name) ? null : mesh.Name,
            IsHidden = mesh.Hidden,
            IsLitByColors = mesh.LightingType is WadMeshLightingType.VertexColors,
            Sphere = new MeshSphere(mesh.BoundingSphere.Center, mesh.BoundingSphere.Radius)
        };
    }

    private static MeshCorner ReadCorner(WadMesh mesh, int index)
    {
        VertexAttributes attributes = mesh.HasAttributes ? mesh.VertexAttributes[index] : default;

        return new MeshCorner(mesh.VertexPositions[index])
        {
            Normal = mesh.HasNormals ? ReadNormal(mesh.VertexNormals[index]) : null,
            Color = mesh.HasColors ? mesh.VertexColors[index] : null,
            Weights = mesh.HasWeights ? ReadWeights(mesh.VertexWeights[index]) : null,
            Glow = attributes.Glow,
            Move = attributes.Move
        };
    }

    // The normals of corners of flat or doubled faces can be no numbers in a wad.
    private static Vector3 ReadNormal(Vector3 normal)
        => float.IsFinite(normal.X) && float.IsFinite(normal.Y) && float.IsFinite(normal.Z) ? normal : Vector3.Zero;

    private static IReadOnlyList<BoneWeight> ReadWeights(VertexWeight weight)
        => [.. weight.Index.Zip(weight.Weight, static (bone, strength) => new BoneWeight(bone, strength)).Where(static bone => bone.Strength > 0.0f)];

    private static MeshFace ReadFace(WadPolygon polygon, Pictures pictures) => new(polygon.Index0, polygon.Index1, polygon.Index2, polygon.IsTriangle ? null : polygon.Index3)
    {
        Texture = polygon.Texture is { Texture: WadTexture texture } area
            ? new MeshTexture(pictures.Get(texture), area.TexCoord0, area.TexCoord1, area.TexCoord2, area.TexCoord3)
            {
                Blend = area.BlendMode.ToString(),
                IsDoubleSided = area.DoubleSided,
                Area = new PictureArea(area.ParentArea.Start, area.ParentArea.End)
            }
            : null,
        Shine = polygon.ShineStrength
    };

    // Many faces show parts of the same few pictures.
    private sealed class Pictures(CancellationToken cancellationToken)
    {
        private readonly Dictionary<WadTexture, ExtensionPicture> _pictures = [];

        public ExtensionPicture Get(WadTexture texture)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!_pictures.TryGetValue(texture, out ExtensionPicture? picture))
                _pictures.Add(texture, picture = ReadPicture(texture.Image));

            return picture;
        }
    }
}
