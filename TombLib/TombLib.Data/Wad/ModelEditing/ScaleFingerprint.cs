#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.Wad.ModelEditing;

/// <summary>Tells whether the parts of an object that a resize scales changed since then.</summary>
public static class ScaleFingerprint
{
    /// <summary>Computes the fingerprint of the vertices, the joints and the positions of the key frames of an object. Textures, colours and rotations do not count, because a size does not change them.</summary>
    /// <param name="wadObject">The moveable or the static.</param>
    /// <returns>The fingerprint.</returns>
    public static Hash Compute(IWadObject wadObject)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        if (wadObject is WadStatic wadStatic)
            Write(writer, wadStatic.Mesh.VertexPositions);

        if (wadObject is WadMoveable moveable)
        {
            foreach (var bone in moveable.Bones)
            {
                Write(writer, [bone.Translation]);
                Write(writer, bone.Mesh.VertexPositions);
            }

            if (moveable.Skin is { } skin)
                Write(writer, skin.VertexPositions);

            foreach (var animation in moveable.Animations)
                Write(writer, animation.KeyFrames.ConvertAll(static keyFrame => keyFrame.Offset));
        }

        writer.Flush();

        return Hash.FromByteArray(stream.ToArray());
    }

    /// <summary>Tells whether parts of an object changed after its scale was remembered.</summary>
    /// <param name="wadObject">The object.</param>
    /// <returns><see langword="true"/> when the object has a scale note and is no longer only what the resizes made of the original.</returns>
    public static bool HasChangedParts(IWadObject wadObject)
        => GetNote(wadObject) is { } note && (note.HasChangedParts || note.Shape != Compute(wadObject));

    /// <summary>Gets the scale note of an object.</summary>
    /// <param name="wadObject">The object.</param>
    /// <returns>The note, or <see langword="null"/> when the object has its original size or cannot be resized.</returns>
    public static WadScaleNote? GetNote(IWadObject wadObject)
        => wadObject switch
        {
            WadMoveable moveable => moveable.ScaleNote,
            WadStatic wadStatic => wadStatic.ScaleNote,
            _ => null
        };

    private static void Write(BinaryWriter writer, IReadOnlyCollection<Vector3> values)
    {
        writer.Write(values.Count);

        foreach (var value in values)
        {
            writer.Write(value.X);
            writer.Write(value.Y);
            writer.Write(value.Z);
        }
    }
}
