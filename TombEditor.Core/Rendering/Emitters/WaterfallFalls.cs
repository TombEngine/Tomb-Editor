using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Rendering.Particles;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Rendering.Emitters;

/// <summary>
/// Finds the floor or the water under the waterfall emitters as Tomb Engine does (<c>ControlWaterfall</c>), and remembers it until something changes. The game
/// does not follow the way of a drop: it looks along a straight line that is a little tilted towards the direction of the emitter.
/// </summary>
internal sealed class WaterfallFalls
{
    /// <summary>How deep the game looks. Without a floor so far down, the drops end where they start.</summary>
    public const float MaxDepth = 18720.0f;

    // How far the line goes to the side on its whole length, in ticks of the speed of the drops.
    private const float LineTicks = 96.0f;

    private const float PartWidth = Level.SectorSizeUnit / 8.0f;
    private const float Step = Level.SectorSizeUnit / 4.0f;

    // The half of the largest cloud of mist, and how high the mist rises.
    private const float Margin = 640.0f;

    private readonly Dictionary<MoveableInstance, WaterfallFall> _falls = [];
    private LevelSpace? _space;
    private bool _isFlipped;

    /// <summary>Forgets everything, because the rooms or the objects changed.</summary>
    public void Forget()
    {
        _falls.Clear();
        _space = null;
    }

    /// <summary>Gets how far the drops of an emitter fall.</summary>
    /// <param name="emitter">The emitter, which is in a room.</param>
    /// <param name="waterfall">Its drops.</param>
    /// <param name="center">The middle of the row in which the drops start, in the level.</param>
    /// <param name="isFlipped">Whether the view shows the flip rooms.</param>
    public WaterfallFall Get(MoveableInstance emitter, in EmitterWaterfall waterfall, Vector3 center, bool isFlipped)
    {
        Level level = emitter.Room.Level;

        if (_space?.Level != level || _isFlipped != isFlipped)
        {
            Forget();
            _isFlipped = isFlipped;
            _space = new LevelSpace(level, isFlipped ? level.ExistingRooms.Where(static room => room.IsAlternate).Select(static room => (int)room.AlternateGroup).ToHashSet() : null);
        }

        if (!_falls.TryGetValue(emitter, out WaterfallFall? fall) || fall.Waterfall != waterfall || fall.Center != center)
        {
            fall = Find(_space, emitter.Room, waterfall, center);
            _falls[emitter] = fall;
        }

        return fall;
    }

    private static WaterfallFall Find(LevelSpace space, Room room, in EmitterWaterfall waterfall, Vector3 center)
    {
        var depths = new float[(int)MathF.Ceiling(waterfall.Width / PartWidth)];
        Vector3 slope = (waterfall.Velocity * LineTicks / MaxDepth) - Vector3.UnitY;

        for (int part = 0; part < depths.Length; part++)
            depths[part] = FindDepth(space, room, center + (waterfall.Across * (((part + 0.5f) / depths.Length) - 0.5f) * waterfall.Width), slope);

        float deepest = depths.Max();
        Vector3 half = Vector3.Abs(waterfall.Across) * waterfall.Width / 2.0f;
        Vector3 way = (waterfall.Velocity * WaterfallParticles.GetFallTicks(0.0f, deepest)) - (Vector3.UnitY * MathF.Max(deepest, 0.0f));
        var margin = new Vector3(Margin);

        return new WaterfallFall(waterfall, center, depths, new BoundingBox(center + Vector3.Min(way, Vector3.Zero) - half - margin, center + Vector3.Max(way, Vector3.Zero) + half + margin));
    }

    private static float FindDepth(LevelSpace space, Room room, Vector3 start, Vector3 slope)
    {
        if (FindStart(space, room, start) is not { } cell)
            return -1.0f;

        // The game follows the line from the room of the emitter, so beyond a doorway it finds nothing.
        if (cell.Room != room || room.Properties.Type is RoomType.Water or RoomType.Quicksand)
            return 0.0f;

        var column = Column.At(space, cell);

        for (float depth = 0.0f; depth <= MaxDepth; depth += Step)
        {
            Vector3 place = start + (slope * depth);
            (VectorInt2 sector, float u, float v) = Split(place);

            if (column.Cell.WorldSector != sector)
            {
                VectorInt2 local = sector - column.Cell.Room.SectorPos;

                if (space.CellOf(column.Cell.Room, local.X, local.Y) is not { } next || space.Locate(next, u, v, place.Y) is not { } entered)
                    return depth;

                if (entered.Room.Properties.Type is RoomType.Water or RoomType.Quicksand)
                    return GetDepthOfSurface(entered, depth);

                column = Column.At(space, entered);
            }

            // A bridge over the last place of the line does not count, because the line came in under it.
            while (place.Y <= column.Top && column.GetGround(MathF.Min(start.Y, place.Y + Step), u, v, out bool isBridge) is var ground && ground >= place.Y)
            {
                // The side of a step can be higher than the place where the line meets it.
                float reached = MathF.Max(start.Y - ground, MathF.Max(depth - Step, 0.0f));

                if (isBridge || column.Cell.IsSolidAt(u, v) || space.Below(column.Cell, u, v) is not { } below)
                    return reached;

                if (below.Room.Properties.Type is RoomType.Water or RoomType.Quicksand)
                    return GetDepthOfSurface(below, reached);

                column = Column.At(space, below);
            }
        }

        return 0.0f;
    }

    // The game knows the surface of water, but not that of quicksand: there the drops end where they start.
    private static float GetDepthOfSurface(RoomCell cell, float depth)
        => cell.IsWater ? depth : 0.0f;

    // Finds the sector over which a drop starts, as the game does from the room of the emitter through its doorways.
    private static RoomCell? FindStart(LevelSpace space, Room room, Vector3 start)
    {
        (VectorInt2 sector, float u, float v) = Split(start);
        var visited = new HashSet<Room>();

        while (visited.Add(room))
        {
            VectorInt2 local = sector - room.SectorPos;

            if (space.CellOf(room, Math.Clamp(local.X, 0, room.NumXSectors - 1), Math.Clamp(local.Y, 0, room.NumZSectors - 1)) is not { } cell)
                return null;

            if (cell.WorldSector == sector)
                return cell.IsSolidAt(u, v) || space.ColumnAt(cell, u, v).Floor >= start.Y ? null : cell;

            room = cell.Room;
        }

        return null;
    }

    private static (VectorInt2 Sector, float U, float V) Split(Vector3 place)
    {
        var sector = new VectorInt2((int)MathF.Floor(place.X / Level.SectorSizeUnit), (int)MathF.Floor(place.Z / Level.SectorSizeUnit));
        return (sector, (place.X / Level.SectorSizeUnit) - sector.X, (place.Z / Level.SectorSizeUnit) - sector.Y);
    }

    // A sector with its bridges, and the height over which nothing of it stops a drop.
    private readonly record struct Column(RoomCell Cell, MoveableInstance[] Bridges, float Top)
    {
        // A bridge can hang in the room under its own or stand up into the one above, so the bridges of both count too.
        public static Column At(LevelSpace space, RoomCell cell)
        {
            Room?[] rooms = [cell.Room, cell.Sector.FloorPortal?.AdjoiningRoom, cell.Sector.CeilingPortal?.AdjoiningRoom];
            MoveableInstance[] bridges = [.. rooms.OfType<Room>().Select(space.VersionOf).SelectMany(room => Pathfinding.Bridges.At(room, cell.WorldSector - room.SectorPos))];
            return new Column(cell, bridges, bridges.Length > 0 ? float.MaxValue : cell.Room.WorldPos.Y + cell.Floor.Max);
        }

        // The highest of the floor and the bridges that are not over a height.
        public float GetGround(float highest, float u, float v, out bool isBridge)
        {
            float ground = Cell.FloorAt(u, v);
            isBridge = false;

            foreach (MoveableInstance bridge in Bridges)
            {
                float height = bridge.WorldPosition.Y - Pathfinding.Bridges.DropAt(Cell.Room.Level.Settings, bridge, (int)(u * Level.SectorSizeUnit), (int)(v * Level.SectorSizeUnit));

                if (height <= ground || height > highest)
                    continue;

                ground = height;
                isBridge = true;
            }

            return ground;
        }
    }
}
