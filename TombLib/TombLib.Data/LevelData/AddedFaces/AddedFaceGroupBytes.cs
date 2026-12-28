#nullable enable

using System;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using TombLib.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// A group of added faces as bytes, for the project file and the clipboard. A later version may only write more behind the last value, so an older one can always read what it knows.
/// </summary>
public static class AddedFaceGroupBytes
{
    private const int NoTexture = -1;

    [Flags]
    private enum GroupFlags : ushort
    {
        None = 0,
        CoversFace = 1,
        IsNotLitByRoom = 2,
        IsFlat = 4,
        HasColors = 8,
        HasTextures = 16,
        All = CoversFace | IsNotLitByRoom | IsFlat | HasColors | HasTextures
    }

    /// <summary>Writes a group.</summary>
    /// <param name="group">The group.</param>
    /// <param name="getNumber">Gets the number that stands for a texture, or a negative one for a texture that cannot be written, so that the face shows what the face of the sector shows.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Write(AddedFaceGroup group, Func<LevelTexture, int> getNumber)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriterEx(stream);

        bool hasColors = false;

        foreach (AddedFaceCorner corner in group.Corners)
            hasColors |= corner.Color != Vector3.One;

        GroupFlags flags = (group.CoversFace ? GroupFlags.CoversFace : GroupFlags.None) | (group.IsLitByRoom ? GroupFlags.None : GroupFlags.IsNotLitByRoom)
            | (group.IsSmooth ? GroupFlags.None : GroupFlags.IsFlat) | (hasColors ? GroupFlags.HasColors : GroupFlags.None)
            | (group.Textures.IsEmpty ? GroupFlags.None : GroupFlags.HasTextures);

        writer.Write((ushort)flags);
        writer.Write((ushort)group.Target.Face);
        writer.Write((byte)(group.Target.Half is { } half ? (int)half + 1 : 0));
        writer.Write(group.ExtensionId);
        writer.Write(group.ExtensionName);
        writer.Write((ushort)group.Corners.Length);

        foreach (AddedFaceCorner corner in group.Corners)
        {
            writer.Write(corner.Along);
            writer.Write(corner.Up);
            writer.Write(corner.OffsetX);
            writer.Write(corner.OffsetY);
            writer.Write(corner.OffsetZ);

            if (hasColors)
                writer.Write(corner.Color);
        }

        writer.Write((ushort)group.Faces.Length);

        for (int i = 0; i < group.Faces.Length; i++)
        {
            AddedFacePolygon face = group.Faces[i];
            writer.Write((byte)face.CornerCount);

            for (int number = 0; number < face.CornerCount; number++)
                writer.Write(face[number]);

            if (!group.Textures.IsEmpty)
                WriteTexture(writer, group.Textures[i], face.CornerCount, getNumber);
        }

        return stream.ToArray();
    }

    /// <summary>Reads a group.</summary>
    /// <param name="bytes">The bytes that <see cref="Write"/> made, here or in another version.</param>
    /// <param name="getTexture">Gets the texture that a number stands for, or <see langword="null"/> when there is none, so that the face shows what the face of the sector shows.</param>
    /// <param name="hasUnknownData">Whether a later version wrote something that this one does not know, so that writing the group again would lose it.</param>
    /// <returns>The group, or <see langword="null"/> when it belongs to a face that this version does not know.</returns>
    /// <exception cref="IOException">The bytes end too early.</exception>
    /// <exception cref="ArgumentException">The bytes do not describe a group.</exception>
    /// <exception cref="FormatException">The bytes of a text are damaged.</exception>
    public static AddedFaceGroup? Read(byte[] bytes, Func<int, LevelTexture?> getTexture, out bool hasUnknownData)
    {
        using var reader = new BinaryReaderEx(new MemoryStream(bytes));

        var flags = (GroupFlags)reader.ReadUInt16();
        int faceNumber = reader.ReadUInt16();
        int halfNumber = reader.ReadByte();
        SurfaceHalf? half = halfNumber == 0 ? null : (SurfaceHalf)(halfNumber - 1);

        hasUnknownData = (flags & ~GroupFlags.All) != 0;

        // A face has 8 bits in the program, so a higher number would become another face.
        SectorFace face = faceNumber < (int)SectorFace.Count ? (SectorFace)faceNumber : SectorFace.Count;

        if (!AddedFaceTarget.IsValid(face, half))
        {
            hasUnknownData = true;
            return null;
        }

        string extension = reader.ReadString();
        string name = reader.ReadString();
        var corners = ImmutableArray.CreateBuilder<AddedFaceCorner>();

        for (int count = reader.ReadUInt16(); count > 0; count--)
        {
            corners.Add(new AddedFaceCorner(reader.ReadUInt16(), reader.ReadUInt16())
            {
                OffsetX = reader.ReadInt16(),
                OffsetY = reader.ReadInt16(),
                OffsetZ = reader.ReadInt16(),
                Color = flags.HasFlag(GroupFlags.HasColors) ? reader.ReadVector3() : Vector3.One
            });
        }

        var faces = ImmutableArray.CreateBuilder<AddedFacePolygon>();
        var textures = ImmutableArray.CreateBuilder<TextureArea>();

        for (int count = reader.ReadUInt16(); count > 0; count--)
        {
            int cornerCount = reader.ReadByte();

            if (cornerCount is not (3 or 4))
                throw new ArgumentException($"A face has {cornerCount} corners.", nameof(bytes));

            faces.Add(cornerCount == 3
                ? new AddedFacePolygon(reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16())
                : new AddedFacePolygon(reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16()));

            if (flags.HasFlag(GroupFlags.HasTextures))
                textures.Add(ReadTexture(reader, cornerCount, getTexture));
        }

        hasUnknownData |= reader.BaseStream.Position < reader.BaseStream.Length;

        return new AddedFaceGroup(extension, new AddedFaceTarget(face, half), corners.ToImmutable(), faces.ToImmutable(), textures.ToImmutable())
        {
            ExtensionName = name,
            CoversFace = flags.HasFlag(GroupFlags.CoversFace),
            IsLitByRoom = !flags.HasFlag(GroupFlags.IsNotLitByRoom),
            IsSmooth = !flags.HasFlag(GroupFlags.IsFlat)
        };
    }

    private static void WriteTexture(BinaryWriterEx writer, in TextureArea area, int cornerCount, Func<LevelTexture, int> getNumber)
    {
        int number = area.Texture is LevelTexture texture ? getNumber(texture) : NoTexture;
        writer.Write(int.Max(number, NoTexture));

        if (number < 0)
            return;

        writer.Write(area.TexCoord0);
        writer.Write(area.TexCoord1);
        writer.Write(area.TexCoord2);

        if (cornerCount == 4)
            writer.Write(area.TexCoord3);

        writer.Write(area.ParentArea.Start);
        writer.Write(area.ParentArea.End);
        writer.Write((ushort)area.BlendMode);
        writer.Write(area.DoubleSided);
    }

    private static TextureArea ReadTexture(BinaryReaderEx reader, int cornerCount, Func<int, LevelTexture?> getTexture)
    {
        int number = reader.ReadInt32();

        if (number < 0)
            return TextureArea.None;

        var area = new TextureArea
        {
            Texture = getTexture(number),
            TexCoord0 = reader.ReadVector2(),
            TexCoord1 = reader.ReadVector2(),
            TexCoord2 = reader.ReadVector2()
        };

        area.TexCoord3 = cornerCount == 4 ? reader.ReadVector2() : area.TexCoord2;
        area.ParentArea = new Rectangle2(reader.ReadVector2(), reader.ReadVector2());
        area.BlendMode = (BlendMode)reader.ReadUInt16();
        area.DoubleSided = reader.ReadBoolean();

        return area.Texture is null ? TextureArea.None : area;
    }
}
