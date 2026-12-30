using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Rendering;

/// <summary>Per-viewport room traversal and culling. Results are borrowed until the next collection.</summary>
internal sealed class RoomVisibility
{
    private readonly Dictionary<Room, BoundingBox> _bounds = [];
    private readonly Dictionary<Room, PortalInstance[]> _portals = [];
    private readonly Dictionary<Room, (int ObjectCount, MemoInstance[] Memos)> _memos = [];
    private readonly HashSet<Room> _visited = [];
    private readonly List<Room> _candidates = [];
    private readonly Frustum _frustum = new();
    private readonly List<Room> _visible = [];
    private float[] _distances = [];

    /// <summary>The rooms that the view shows, also those that the camera does not see, valid until the next collection.</summary>
    public IReadOnlyList<Room> ShownRooms => _candidates;

    /// <summary>Rooms in draw order for the displayed camera, valid until the next cull or clear.</summary>
    public ReadOnlySpan<Room> VisibleRooms => CollectionsMarshal.AsSpan(_visible);

    /// <summary>The rooms of the last <see cref="Collect"/>, also those outside of the view.</summary>
    public ReadOnlySpan<Room> CollectedRooms => CollectionsMarshal.AsSpan(_candidates);

    /// <summary>Returns the room label anchor using the same cached sector heights as culling.</summary>
    public Vector3 GetWorldCenter(Room room) => GetWorldCenter(GetBounds(room));

    private static Vector3 GetWorldCenter(BoundingBox bounds)
    {
        // WorldBoundingBox ends at the last sector origin. Room.GetLocalCenter includes the final half-sector.
        return bounds.Center + new Vector3(Level.HalfSectorSizeUnit, 0.0f, Level.HalfSectorSizeUnit);
    }

    private BoundingBox GetBounds(Room room)
    {
        if (!_bounds.TryGetValue(room, out var bounds))
        {
            bounds = room.WorldBoundingBox;
            _bounds.Add(room, bounds);
        }

        return bounds;
    }

    // The added faces can reach out of the room. They do not move its label.
    private static BoundingBox IncludeAddedFaces(Room room, BoundingBox bounds)
    {
        if (room.Added?.Bounds is not { } added)
            return bounds;

        return new BoundingBox(Vector3.Min(bounds.Minimum, added.Minimum + room.WorldPos), Vector3.Max(bounds.Maximum, added.Maximum + room.WorldPos));
    }

    /// <summary>Returns memo references in room order so edits to text and visibility apply immediately.</summary>
    public ReadOnlySpan<MemoInstance> GetMemos(Room room)
    {
        var objects = room.Objects;

        if (!_memos.TryGetValue(room, out var entry) || entry.ObjectCount != objects.Count)
        {
            entry = (objects.Count, objects.OfType<MemoInstance>().ToArray());
            _memos[room] = entry;
        }

        return entry.Memos;
    }

    public void InvalidateMemos(Room room) => _memos.Remove(room);

    public void Invalidate(Room room)
    {
        _bounds.Remove(room);
        InvalidateMemos(room);
        _portals.Remove(room);
    }

    public void InvalidatePortals() => _portals.Clear();

    public void Clear()
    {
        _bounds.Clear();
        _memos.Clear();
        _portals.Clear();
        _visited.Clear();
        _candidates.Clear();
        _visible.Clear();
    }

    /// <summary>Takes rooms that somebody named, instead of collecting them.</summary>
    /// <param name="rooms">The rooms.</param>
    public void Show(IEnumerable<Room> rooms)
    {
        _candidates.Clear();
        _candidates.AddRange(rooms);
    }

    public List<Room> Collect(Level level, Room selected, bool all, bool throughPortals, int maxDepth, Vector3 cameraDirection)
    {
        _candidates.Clear();
        _visited.Clear();
        bool flipped = selected.IsAlternate;

        if (all)
        {
            foreach (var room in level.Rooms)
            {
                if (room is not null && !room.IsAlternate)
                    _candidates.Add(flipped ? room.AlternateRoom ?? room : room);
            }

            return _candidates;
        }

        _candidates.Add(selected);

        if (!throughPortals)
            return _candidates;

        // A breadth-first walk reaches each room by its shortest visible path.
        // The output list doubles as the queue, with one range per portal depth.
        _visited.Add(selected);
        int start = 0;

        for (int depth = 0; depth < maxDepth && start < _candidates.Count; depth++)
        {
            int end = _candidates.Count;

            for (; start < end; start++)
            {
                var room = _candidates[start];

                if (!_portals.TryGetValue(room, out var portals))
                {
                    portals = [.. room.Portals];
                    _portals.Add(room, portals);
                }

                foreach (var portal in portals)
                {
                    if (depth > 1 && Facing(portal.Direction, cameraDirection) < -0.1f)
                        continue;

                    var adjoining = portal.AdjoiningRoom;
                    var next = flipped ? adjoining.AlternateRoom ?? adjoining : adjoining.AlternateBaseRoom ?? adjoining;

                    if (_visited.Add(next))
                        _candidates.Add(next);
                }
            }
        }

        return _candidates;
    }

    private static float Facing(PortalDirection direction, Vector3 cameraDirection) => direction switch
    {
        PortalDirection.WallPositiveX => -cameraDirection.X,
        PortalDirection.WallNegativeX => cameraDirection.X,
        PortalDirection.WallPositiveZ => -cameraDirection.Z,
        PortalDirection.WallNegativeZ => cameraDirection.Z,
        PortalDirection.Floor => cameraDirection.Y,
        PortalDirection.Ceiling => -cameraDirection.Y,
        _ => 0.0f
    };

    /// <summary>Returns visible rooms from far to near. The span is valid until the next cull or clear.</summary>
    public ReadOnlySpan<Room> CullAndSort(Matrix4x4 viewProjection, Vector3 cameraPosition)
    {
        _frustum.Update(viewProjection);

        if (_distances.Length < _candidates.Count)
            _distances = new float[_candidates.Count];

        _visible.Clear();

        for (int i = 0; i < _candidates.Count; i++)
        {
            var room = _candidates[i];

            var bounds = GetBounds(room);

            if (!_frustum.Contains(IncludeAddedFaces(room, bounds)))
                continue;

            _distances[_visible.Count] = Vector3.DistanceSquared(cameraPosition, GetWorldCenter(bounds));
            _visible.Add(room);
        }

        var visible = CollectionsMarshal.AsSpan(_visible);
        _distances.AsSpan(0, visible.Length).Sort(visible);
        visible.Reverse();
        return visible;
    }
}
