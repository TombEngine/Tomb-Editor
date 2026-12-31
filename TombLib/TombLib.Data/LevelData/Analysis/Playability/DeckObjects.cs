#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>How an object makes a floor in the air.</summary>
internal enum DeckKind
{
    /// <summary>A bridge: a floor at all times.</summary>
    Bridge,

    /// <summary>A trapdoor that a trigger opens: a floor while it is shut.</summary>
    Trapdoor,

    /// <summary>A trapdoor in the floor or the ceiling that Lara opens herself.</summary>
    OwnTrapdoor,

    /// <summary>A floor that breaks or falls under her: she can walk on it, and get through where it was.</summary>
    Breaking,

    /// <summary>A bridge that a trigger lets down: a floor over the two sectors before it once it is open.</summary>
    Drawbridge
}

/// <summary>The objects that make a floor in the air: bridges, trapdoors, drawbridges and floors that break. A static mesh makes none in any engine.</summary>
/// <remarks>
/// The heights and the sides are those of TRX (<c>game/objects/general/bridge_common.c</c>, <c>trapdoor.c</c>, <c>drawbridge.c</c>, <c>game/objects/traps/falling_block.c</c>): the top of a bridge is
/// the height of the object, a tilted one falls away from there by one click for each tilt, to its -X side at 0 degrees; a falling block is as high as its frame. TombEngine has the same tilt
/// (<c>GetTiltOffset</c> in <c>Objects/Generic/Object/generic_bridge.cpp</c>), and takes the sectors and the height of a bridge from its bounding box (<c>BridgeObject::AssignSectors</c>); so do the
/// trapdoors of both. A bridge of TRX is over its own sector alone, which its box covers.
/// </remarks>
internal static partial class DeckObjects
{
    // Objects of the box of a bridge reach a little over the edges of its sectors, so a sector counts when its middle is under the box.
    private const float Middle = 0.5f * Level.SectorSizeUnit;

    /// <summary>Tells whether an object makes a floor.</summary>
    /// <param name="slotName">The name of its slot (<see cref="PlayRoles.SlotName"/>).</param>
    /// <returns>How it does, or <see langword="null"/> for any other object.</returns>
    public static DeckKind? KindOf(string slotName)
    {
        string name = slotName.ToUpperInvariant().Replace(' ', '_');

        if (name.StartsWith("BRIDGE", StringComparison.Ordinal))
            return DeckKind.Bridge;

        if (name.StartsWith("FLOOR_TRAPDOOR", StringComparison.Ordinal) || name.StartsWith("CEILING_TRAPDOOR", StringComparison.Ordinal))
            return DeckKind.OwnTrapdoor;

        if (name.Contains("TRAPDOOR", StringComparison.Ordinal))
            return DeckKind.Trapdoor;

        if (name is "CRUMBLING_FLOOR" or "FALLING_BLOCK" or "FALLING_BLOCK2")
            return DeckKind.Breaking;

        return name == "DRAWBRIDGE" ? DeckKind.Drawbridge : null;
    }

    /// <summary>Lays the floors of an object in a space.</summary>
    /// <param name="space">The space.</param>
    /// <param name="moveable">The object, in a room of the level.</param>
    /// <param name="kind">How it makes a floor.</param>
    /// <param name="slotName">The name of its slot.</param>
    /// <returns>The floors that lie in the open space of the level.</returns>
    public static IEnumerable<Deck> Lay(LevelSpace space, MoveableInstance moveable, DeckKind kind, string slotName)
    {
        if (moveable.Room is not { } home)
            yield break;

        Room room = space.VersionOf(home);
        BoundingBox? box = BoxOf(moveable);

        // Only the slots of Tomb Engine and the objects whose frame is their height go by the box; the others lie at the height of the object.
        bool isBoxed = slotName.Equals("BRIDGE_CUSTOM", StringComparison.OrdinalIgnoreCase) || kind == DeckKind.Breaking;
        float top = home.WorldPos.Y + moveable.Position.Y + (isBoxed ? box?.Maximum.Y ?? 0.0f : 0.0f);
        float tilt = TiltOf(slotName) * Level.FullClickHeight;

        foreach (VectorInt2 sector in SectorsOf(moveable, kind, box))
        {
            if (room.CoordinateInvalid(sector) || space.CellOf(room, sector.X, sector.Y) is not { } cell)
                continue;

            var deck = new Deck(top - tilt, RiseOf(moveable.RotationY, tilt));

            // One that rests on the floor is no second floor.
            if (deck.TopAt(0.5f, 0.5f) <= space.Settle(cell).FloorAt(0.5f, 0.5f) + 1.0f)
                continue;

            if (space.Lay(cell, deck) is not null)
                yield return deck;
        }
    }

    // How much the top rises on X and on Z: toward +X at 0 degrees, turned with the object.
    private static Vector2 RiseOf(float rotationY, float tilt) => DoorBlock.SideOf(rotationY) switch
    {
        Direction.NegativeZ => new Vector2(tilt, 0.0f),
        Direction.NegativeX => new Vector2(0.0f, -tilt),
        Direction.PositiveZ => new Vector2(-tilt, 0.0f),
        _ => new Vector2(0.0f, tilt)
    };

    private static int TiltOf(string slotName)
    {
        Match match = Tilt().Match(slotName);

        return match.Success ? int.Parse(match.Groups["clicks"].ValueSpan, CultureInfo.InvariantCulture) : 0;
    }

    private static IEnumerable<VectorInt2> SectorsOf(MoveableInstance moveable, DeckKind kind, BoundingBox? box)
    {
        VectorInt2 own = moveable.SectorPosition;

        if (kind == DeckKind.Drawbridge)
        {
            VectorInt2 ahead = DoorBlock.OffsetOf(moveable.RotationY);
            return [own + ahead, own + ahead * 2];
        }

        if (box is not { } bounds || kind == DeckKind.Breaking)
            return [own];

        (float sin, float cos) = MathF.SinCos(moveable.RotationY * MathF.PI / 180.0f);
        Vector2[] corners = [.. from x in new[] { bounds.Minimum.X, bounds.Maximum.X }
                                from z in new[] { bounds.Minimum.Z, bounds.Maximum.Z }
                                select new Vector2(moveable.Position.X + x * cos + z * sin, moveable.Position.Z - x * sin + z * cos)];

        (int fromX, int toX) = Under(corners.Min(static corner => corner.X), corners.Max(static corner => corner.X));
        (int fromZ, int toZ) = Under(corners.Min(static corner => corner.Y), corners.Max(static corner => corner.Y));

        IEnumerable<VectorInt2> sectors =
            from x in Enumerable.Range(fromX, Math.Max(toX - fromX + 1, 0))
            from z in Enumerable.Range(fromZ, Math.Max(toZ - fromZ + 1, 0))
            select new VectorInt2(x, z);

        return sectors.DefaultIfEmpty(own);
    }

    // The sectors whose middle is between two positions.
    private static (int First, int Last) Under(float from, float to)
        => ((int)MathF.Ceiling((from - Middle) / Level.SectorSizeUnit), (int)MathF.Floor((to - Middle) / Level.SectorSizeUnit));

    private static BoundingBox? BoxOf(MoveableInstance moveable)
    {
        WadMoveable? wadMoveable = moveable.Room?.Level.Settings.WadTryGetMoveable(moveable.WadObjectId);

        return wadMoveable?.Animations.FirstOrDefault()?.KeyFrames.FirstOrDefault()?.BoundingBox is { } box && box.Maximum.X > box.Minimum.X && box.Maximum.Z > box.Minimum.Z ? box : null;
    }

    [GeneratedRegex(@"TILT[_ ]?(?<clicks>[1-4])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Tilt();
}
