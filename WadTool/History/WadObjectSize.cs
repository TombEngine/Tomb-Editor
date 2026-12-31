#nullable enable

using System.Linq;
using TombLib.Wad;

namespace WadTool.History;

/// <summary>Estimates the bytes that the data of a wad object holds, so the undo history can keep within its budget. The numbers are the layout of the data, not a measurement.</summary>
public static class WadObjectSize
{
    private const long ObjectOverhead = 256;
    internal const long PolygonBytes = 100;
    private const long VertexBytes = 12 + 12 + 12 + 96 + 8;
    private const long KeyFrameBytes = 24 + 12 + 64;
    private const long AngleBytes = 12;
    private const long SpriteBytes = 64;

    /// <summary>Estimates the bytes of an object of a wad.</summary>
    /// <param name="wadObject">The object, or <see langword="null"/> for none.</param>
    /// <returns>The estimate; zero for none.</returns>
    public static long Estimate(IWadObject? wadObject)
        => wadObject switch
        {
            WadMoveable moveable => EstimateMoveable(moveable),
            WadStatic wadStatic => ObjectOverhead + EstimateMesh(wadStatic.Mesh) + wadStatic.Lights.Count * 32L + EstimateNote(wadStatic.ScaleNote),
            WadSpriteSequence sequence => ObjectOverhead + sequence.Sprites.Count * SpriteBytes,
            _ => 0
        };

    /// <summary>Estimates the bytes of a mesh.</summary>
    /// <param name="mesh">The mesh, or <see langword="null"/> for none.</param>
    /// <returns>The estimate; zero for none.</returns>
    public static long EstimateMesh(WadMesh? mesh)
        => mesh is null ? 0 : ObjectOverhead + mesh.VertexPositions.Count * VertexBytes + mesh.Polys.Count * PolygonBytes;

    private static long EstimateNote(WadScaleNote? note)
        => note is null ? 0 : ObjectOverhead + note.Meshes.Concat(note.Movements).Concat(note.Boxes).Sum(static numbers => (long)(numbers.Original.Length + numbers.Current.Length) * sizeof(float));

    private static long EstimateMoveable(WadMoveable moveable)
    {
        long bytes = ObjectOverhead + EstimateMesh(moveable.Skin) + EstimateNote(moveable.ScaleNote);

        foreach (var bone in moveable.Bones)
            bytes += ObjectOverhead + EstimateMesh(bone.Mesh);

        foreach (var animation in moveable.Animations)
        {
            bytes += ObjectOverhead + animation.AnimCommands.Count * 32L + animation.StateChanges.Count * 64L;
            bytes += animation.KeyFrames.Sum(static frame => KeyFrameBytes + frame.Angles.Count * AngleBytes);
        }

        return bytes;
    }
}
