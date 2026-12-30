using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Triggers;
using TombLib.Wad.Catalog;

namespace TombEditor.Pathfinding;

/// <summary>The flat, tilted and custom bridges of a level, which carry an enemy and stop the drops of a waterfall.</summary>
internal static partial class Bridges
{
    // One turn in the level file.
    private const int FullTurn = 0x10000;

    /// <summary>Tells whether a moveable is a bridge.</summary>
    /// <param name="version">The game version of the level; a moveable that was just deleted has no room to ask.</param>
    /// <param name="moveable">The moveable.</param>
    /// <returns><see langword="true"/> when its slot is one of a bridge.</returns>
    public static bool IsBridge(TRVersion.Game version, MoveableInstance moveable)
        => TriggerTypeDefaults.OfMoveable(version, moveable.WadObjectId.TypeId) == TriggerType.Dummy;

    /// <summary>Finds the bridges over a sector. The objects of a room stay where they are when its flip room is shown.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector in the room.</param>
    public static IEnumerable<MoveableInstance> At(Room room, VectorInt2 sector)
        => room.Objects.Concat(room.AlternateBaseRoom?.Objects ?? []).OfType<MoveableInstance>()
            .Where(moveable => moveable.SectorPosition == sector && IsBridge(room.Level.Settings.GameVersion, moveable));

    /// <summary>
    /// Gets how far the surface of a bridge is under its object at a point, as the engine computes it (tomb4 and tomb5 <c>BridgeTilt1Floor</c>, TRX <c>objects/general/bridge.c</c>, TombEngine
    /// <c>GetTiltOffset</c>): for each click of the tilt a quarter of the distance from the high edge. A custom bridge counts as a flat one, because its surface is that of its model.
    /// </summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="bridge">The bridge.</param>
    /// <param name="x">The point on X, in whole units in the sector of the bridge.</param>
    /// <param name="z">The point on Z, in whole units in the sector of the bridge.</param>
    /// <returns>The distance in units.</returns>
    public static int DropAt(LevelSettings settings, MoveableInstance bridge, int x, int z)
    {
        Match tilt = TiltInName().Match(TrCatalog.GetMoveableName(settings.GameVersion, bridge.WadObjectId.TypeId));
        int clicks = tilt.Success ? int.Parse(tilt.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
        ObjectRules rules = settings.Engine.Objects;

        if (rules.HasBridgesOfAnyAngle)
        {
            (float sin, float cos) = MathF.SinCos(bridge.RotationY * MathF.PI / 180.0f);
            VectorInt2 sector = bridge.SectorPosition;
            float fromMiddle = (x + sector.X * Level.SectorSizeUnit - bridge.Position.X) * cos - (z + sector.Y * Level.SectorSizeUnit - bridge.Position.Z) * sin;

            return (int)MathF.Round(clicks * (rules.BridgeEdge / 2.0f - fromMiddle) / 4.0f);
        }

        int distance = Math.Min((int)Math.Round(bridge.RotationY * (FullTurn / 360.0)), FullTurn - 1) switch
        {
            0 => rules.BridgeEdge - x,
            FullTurn / 4 => z,
            FullTurn / 2 => x,
            _ => rules.BridgeEdge - z
        };

        return clicks * distance / 4;
    }

    // "Bridge (tilt = 1)", "BRIDGE_TILT1" and "Bridge 2 tilt 1".
    [GeneratedRegex("tilt[^0-9]*([0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TiltInName();
}
