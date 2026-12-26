#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking.Preview;
using TombLib.Rendering.Graphics.Rhi;

namespace TombEditor.Rendering;

/// <summary>
/// The animated faces of a room in a buffer of their own, which is written again when one of their pictures changes. The rest of the room stays in the buffer that never changes.
/// </summary>
internal sealed class AnimatedRoomMesh : IDisposable
{
    private readonly IRhiDevice _device;
    private readonly BufferHandle _buffer;
    private readonly LevelRenderer.RoomVertex[] _vertices;

    // What each vertex shows: the number of its pictures and the corner of the frame. A vertex without one keeps the texture that it has.
    private readonly (ushort Pictures, byte Corner)?[] _sources;
    private readonly AnimatedFacePictures[] _pictures;
    private readonly (int Frame, Vector2 Scroll)?[] _shown;
    private readonly bool[] _changed;

    /// <summary>Makes the mesh.</summary>
    /// <param name="device">The graphics device.</param>
    /// <param name="faces">The animated faces with their pictures, in the order of their vertices in the room.</param>
    /// <param name="vertices">The vertices, sorted by how they are drawn and then in the order of the faces. A double-sided triangle has the three of its back behind its own.
    /// A triangle with a light above 1.0 has the same vertices once more behind these, which add that light.</param>
    /// <param name="solidEnd">The number of vertices that are drawn solid.</param>
    /// <param name="cutoutEnd">The end of the vertices with holes, which come next. The blended ones are the last.</param>
    /// <param name="room">The room.</param>
    /// <param name="addsPlainLight">Whether the vertices that add light show no texture.</param>
    public AnimatedRoomMesh(IRhiDevice device, IReadOnlyList<(AnimatedRoomFace Face, AnimatedFacePictures Pictures)> faces, ReadOnlySpan<LevelRenderer.RoomVertex> vertices,
        int solidEnd, int cutoutEnd, Room room, bool addsPlainLight)
    {
        _device = device;
        _vertices = vertices.ToArray();
        _sources = new (ushort, byte)?[_vertices.Length];

        var numbers = new Dictionary<AnimatedFacePictures, ushort>();
        Span<int> next = [0, 0, solidEnd, cutoutEnd];

        foreach ((AnimatedRoomFace face, AnimatedFacePictures pictures) in faces)
        {
            if (!numbers.TryGetValue(pictures, out ushort number))
                numbers.Add(pictures, number = checked((ushort)numbers.Count));

            ref int start = ref next[(int)pictures.Pass];

            for (int triangle = 0; triangle < face.Corners.Count; triangle += 3)
            {
                bool doubleSided = room.RoomGeometry.TriangleTextureAreas[(face.FirstVertex + triangle) / 3].DoubleSided;

                for (int i = 0; i < 3; i++)
                {
                    _sources[start + i] = (number, face.Corners[triangle + i]);

                    if (doubleSided)
                        _sources[start + 5 - i] = _sources[start + i];
                }

                int count = doubleSided ? 6 : 3;
                int end = start + count;

                if (end < _vertices.Length && _vertices[end].OnlyAddsLight)
                {
                    if (!addsPlainLight)
                        Array.Copy(_sources, start, _sources, end, count);

                    end += count;
                }

                start = end;
            }
        }

        _pictures = new AnimatedFacePictures[numbers.Count];
        numbers.Keys.CopyTo(_pictures, 0);
        _shown = new (int, Vector2)?[_pictures.Length];
        _changed = new bool[_pictures.Length];

        Bounds = GetBounds(_vertices);

        _buffer = device.CreateBuffer(
            new BufferDesc(
                sizeBytes: MemoryMarshal.AsBytes(_vertices.AsSpan()).Length,
                usage: BufferUsage.DynamicVertex,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "AnimatedFaces:" + (room.Name ?? "?")),
            ReadOnlySpan<byte>.Empty);

        Mesh = new LevelRenderer.RoomMesh(_buffer, 0, solidEnd, cutoutEnd, _vertices.Length, false);
    }

    /// <summary>Gets the faces as the renderer draws a room.</summary>
    public LevelRenderer.RoomMesh Mesh { get; }

    /// <summary>Gets the box around the faces in the level.</summary>
    public BoundingBox Bounds { get; }

    /// <summary>Puts the pictures of a time onto the faces. The buffer is only written when one of them is another one than last time.</summary>
    /// <param name="commands">The commands of the frame.</param>
    /// <param name="time">The time since the animations started.</param>
    /// <returns>The time at which the next picture changes.</returns>
    public TimeSpan Show(ICommandList commands, TimeSpan time)
    {
        TimeSpan nextChange = TimeSpan.MaxValue;
        bool changes = false;

        for (int i = 0; i < _pictures.Length; i++)
        {
            TexturePlayback playback = _pictures[i].Playback;
            var picture = playback.GetPicture(time);

            _changed[i] = picture != _shown[i];
            _shown[i] = picture;
            changes |= _changed[i];

            if (playback.GetNextChange(time) is { } change && change < nextChange)
                nextChange = change;
        }

        if (changes)
        {
            WriteChangedPictures();
            commands.UpdateBuffer(_buffer, 0, MemoryMarshal.AsBytes(_vertices.AsSpan()));
        }

        return nextChange;
    }

    /// <inheritdoc/>
    public void Dispose()
        => _device.Destroy(_buffer);

    private void WriteChangedPictures()
    {
        for (int i = 0; i < _vertices.Length; i++)
        {
            if (_sources[i] is not (ushort number, byte corner))
                continue;

            if (_changed[number] && _shown[number] is { } picture)
            {
                AnimatedFacePictures pictures = _pictures[number];
                _vertices[i].SetTexture(pictures.GetUv(picture, corner), pictures.GetLayer(picture.Frame));
            }
        }
    }

    private static BoundingBox GetBounds(LevelRenderer.RoomVertex[] vertices)
    {
        var minimum = new Vector3(float.PositiveInfinity);
        var maximum = new Vector3(float.NegativeInfinity);

        foreach (ref readonly LevelRenderer.RoomVertex vertex in vertices.AsSpan())
        {
            minimum = Vector3.Min(minimum, vertex.Position);
            maximum = Vector3.Max(maximum, vertex.Position);
        }

        return new BoundingBox(minimum, maximum);
    }
}
