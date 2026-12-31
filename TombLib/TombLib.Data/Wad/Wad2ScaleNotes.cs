#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using TombLib.IO;
using TombLib.Utils;

namespace TombLib.Wad;

/// <summary>Writes and reads the scale note of an object of a wad2. An object without a note gets no chunk.</summary>
internal static class Wad2ScaleNotes
{
    private const int HashSize = 16;

    /// <summary>Writes the note of an object into the chunk of the object.</summary>
    /// <param name="chunkIO">The writer.</param>
    /// <param name="note">The note, or <see langword="null"/> to write nothing.</param>
    public static void Write(ChunkWriter chunkIO, WadScaleNote? note)
    {
        if (note is null)
            return;

        chunkIO.WriteChunkWithChildren(Wad2Chunks.Scale, () =>
        {
            byte[] shape = new byte[HashSize];
            BinaryPrimitives.WriteUInt64LittleEndian(shape, note.Shape.HashLow);
            BinaryPrimitives.WriteUInt64LittleEndian(shape.AsSpan(sizeof(ulong)), note.Shape.HashHigh);

            chunkIO.WriteChunkVector3(Wad2Chunks.ScaleFactors, note.Factors);
            chunkIO.WriteChunkVector3(Wad2Chunks.ScaleMovementFactors, note.MovementFactors);
            chunkIO.WriteChunkBool(Wad2Chunks.ScaleResizedMovement, note.ResizedMovement);
            chunkIO.WriteChunkBool(Wad2Chunks.ScaleHasChangedParts, note.HasChangedParts);
            chunkIO.WriteChunkArrayOfBytes(Wad2Chunks.ScaleShape, shape);

            Write(chunkIO, Wad2Chunks.ScaleMeshNumbers, note.Meshes);
            Write(chunkIO, Wad2Chunks.ScaleMovementNumbers, note.Movements);
            Write(chunkIO, Wad2Chunks.ScaleBoxNumbers, note.Boxes);
        });
    }

    /// <summary>Reads the note of an object from its chunk.</summary>
    /// <param name="chunkIO">The reader, inside the chunk.</param>
    /// <returns>The note, or <see langword="null"/> when it has no factors that a resize can use.</returns>
    public static WadScaleNote? Read(ChunkReader chunkIO)
    {
        var factors = Vector3.Zero;
        var movementFactors = Vector3.One;
        bool resizedMovement = false;
        bool hasChangedParts = false;
        Hash shape = default;
        List<WadScaledNumbers> meshes = [];
        List<WadScaledNumbers> movements = [];
        List<WadScaledNumbers> boxes = [];

        chunkIO.ReadChunks((id, chunkSize) =>
        {
            if (id == Wad2Chunks.ScaleFactors)
            {
                factors = chunkIO.ReadChunkVector3(chunkSize);
            }
            else if (id == Wad2Chunks.ScaleMovementFactors)
            {
                movementFactors = chunkIO.ReadChunkVector3(chunkSize);
            }
            else if (id == Wad2Chunks.ScaleResizedMovement)
            {
                resizedMovement = chunkIO.ReadChunkBool(chunkSize);
            }
            else if (id == Wad2Chunks.ScaleHasChangedParts)
            {
                hasChangedParts = chunkIO.ReadChunkBool(chunkSize);
            }
            else if (id == Wad2Chunks.ScaleShape && chunkSize == HashSize)
            {
                byte[] bytes = chunkIO.ReadChunkArrayOfBytes(chunkSize);
                shape = new Hash { HashLow = BinaryPrimitives.ReadUInt64LittleEndian(bytes), HashHigh = BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(sizeof(ulong))) };
            }
            else if (id == Wad2Chunks.ScaleMeshNumbers)
            {
                meshes.Add(ReadNumbers(chunkIO, chunkSize));
            }
            else if (id == Wad2Chunks.ScaleMovementNumbers)
            {
                movements.Add(ReadNumbers(chunkIO, chunkSize));
            }
            else if (id == Wad2Chunks.ScaleBoxNumbers)
            {
                boxes.Add(ReadNumbers(chunkIO, chunkSize));
            }
            else
            {
                return false;
            }

            return true;
        });

        if (!IsUsable(factors) || !IsUsable(movementFactors))
            return null;

        return new WadScaleNote
        {
            Factors = factors,
            MovementFactors = movementFactors,
            ResizedMovement = resizedMovement,
            HasChangedParts = hasChangedParts,
            Shape = shape,
            Meshes = meshes,
            Movements = movements,
            Boxes = boxes
        };
    }

    // The originals, then as many current numbers.
    private static void Write(ChunkWriter chunkIO, ChunkId id, IReadOnlyList<WadScaledNumbers> parts)
    {
        foreach (var (original, current) in parts)
        {
            byte[] bytes = new byte[(original.Length + current.Length) * sizeof(float)];

            Buffer.BlockCopy(original, 0, bytes, 0, original.Length * sizeof(float));
            Buffer.BlockCopy(current, 0, bytes, original.Length * sizeof(float), current.Length * sizeof(float));
            chunkIO.WriteChunkArrayOfBytes(id, bytes);
        }
    }

    private static WadScaledNumbers ReadNumbers(ChunkReader chunkIO, long chunkSize)
    {
        byte[] bytes = chunkIO.ReadChunkArrayOfBytes(chunkSize);
        int count = bytes.Length / (2 * sizeof(float));
        var numbers = new WadScaledNumbers(new float[count], new float[count]);

        Buffer.BlockCopy(bytes, 0, numbers.Original, 0, count * sizeof(float));
        Buffer.BlockCopy(bytes, count * sizeof(float), numbers.Current, 0, count * sizeof(float));

        return numbers;
    }

    private static bool IsUsable(Vector3 factors)
        => factors is { X: > 0.0f and < float.PositiveInfinity, Y: > 0.0f and < float.PositiveInfinity, Z: > 0.0f and < float.PositiveInfinity };
}
