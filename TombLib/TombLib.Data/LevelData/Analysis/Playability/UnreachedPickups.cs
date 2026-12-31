#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Triggers;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>Finds the pickups that are no key, puzzle item or secret and that Lara does not get to: ammunition, medipacks, weapons, flares.</summary>
/// <remarks>
/// Lara does not need them, so it says nothing of a pickup that she may get all the same: one that starts invisible, that a trigger, a script or an event set names, that lies where an enemy stands, which then carries it
/// (<see cref="BroughtItems"/>), or in a container, and one that lies within her arms' reach of a place that she gets to.
/// </remarks>
internal static class UnreachedPickups
{
    // Half a sector from the edge of a place where she stands, and four clicks up or down.
    private const float ArmsLength = Level.SectorSizeUnit / 2;
    private const float ArmsHeight = Level.SectorSizeUnit;

    // The gold rose, which counts as a secret in TR5 without a trigger for it.
    private const string SecretSlot = "GOLDROSE_ITEM";

    /// <summary>Finds the pickups of a level.</summary>
    /// <param name="report">The report of the level.</param>
    /// <param name="level">The level.</param>
    /// <returns>The pickups, without a look at the scripts.</returns>
    public static IReadOnlyList<MoveableInstance> Of(PlayabilityReport report, Level level)
    {
        MoveableInstance[] missed = [.. report.Items.Where(static item => item is { Role: PlayRole.Pickup, ReachedAt: null, StartsHidden: false, Missing: false, Place: not null }).Select(static item => item.Item)];

        if (missed.Length == 0)
            return missed;

        HashSet<MoveableInstance> acted = [.. level.ExistingRooms.SelectMany(static room => room.Triggers).SelectMany(ActedOnBy)];
        MoveableInstance[] left = [.. missed.Where(item => !acted.Contains(item) && !IsSecret(item, level) && !IsInContainer(item, level) && BroughtItems.CarrierOf(item, level.Settings) is null)];

        return left.Length == 0 ? left : FartherThanArms(left, report);
    }

    // A pickup trigger only waits until she took it.
    private static IEnumerable<MoveableInstance> ActedOnBy(TriggerInstance trigger)
        => trigger.NamedMoveables().Where(item => trigger.TriggerType != TriggerType.Pickup || trigger.NamingOf(item) != TriggerNaming.Triggers);

    private static bool IsSecret(MoveableInstance item, Level level)
        => PlayRoles.SlotName(level.Settings.GameVersion, item.WadObjectId.TypeId) == SecretSlot
            || item.Room?.GetSectorTry(item.SectorPosition.X, item.SectorPosition.Y)?.Triggers.Any(static trigger => trigger.TargetType == TriggerTargetType.Secret) == true;

    // She takes them from the sector before it.
    private static bool IsInContainer(MoveableInstance item, Level level)
        => item.Room?.Objects.OfType<MoveableInstance>().Any(other => Math.Abs(other.SectorPosition.X - item.SectorPosition.X) <= 1 && Math.Abs(other.SectorPosition.Y - item.SectorPosition.Y) <= 1
            && AwaitedObjects.IsContainer(PlayRoles.SlotName(level.Settings.GameVersion, other.WadObjectId.TypeId))) == true;

    private static IReadOnlyList<MoveableInstance> FartherThanArms(MoveableInstance[] items, PlayabilityReport report)
    {
        // The items by the sectors from which they may be within reach, so that all places are gone through once.
        var around = new Dictionary<VectorInt2, List<MoveableInstance>>();

        foreach (MoveableInstance item in items)
        {
            VectorInt2 at = SectorOf(item);

            for (int x = -1; x <= 1; x++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    var sector = new VectorInt2(at.X + x, at.Y + z);

                    if (!around.TryGetValue(sector, out List<MoveableInstance>? near))
                        around[sector] = near = [];

                    near.Add(item);
                }
            }
        }

        var within = new HashSet<MoveableInstance>(ReferenceEqualityComparer.Instance);

        foreach (RoomCell place in report.Reached.Keys)
        {
            if (around.TryGetValue(place.WorldSector, out List<MoveableInstance>? near))
                within.UnionWith(near.Where(item => IsWithinArms(item, place)));
        }

        return [.. items.Where(item => !within.Contains(item))];
    }

    private static bool IsWithinArms(MoveableInstance item, RoomCell place)
    {
        // Where the item is, in sectors from the corner of the place.
        float x = item.WorldPosition.X / Level.SectorSizeUnit - place.WorldSector.X;
        float z = item.WorldPosition.Z / Level.SectorSizeUnit - place.WorldSector.Y;
        float u = Math.Clamp(x, 0.0f, 1.0f);
        float v = Math.Clamp(z, 0.0f, 1.0f);

        if (MathF.Max(MathF.Abs(x - u), MathF.Abs(z - v)) * Level.SectorSizeUnit >= ArmsLength)
            return false;

        float bottom = place.FloorAt(u, v);
        float top = place.IsWater ? place.CeilingAt(u, v) : bottom;

        return item.WorldPosition.Y >= bottom - ArmsHeight && item.WorldPosition.Y <= top + ArmsHeight;
    }

    private static VectorInt2 SectorOf(MoveableInstance item)
        => new((int)MathF.Floor(item.WorldPosition.X / Level.SectorSizeUnit), (int)MathF.Floor(item.WorldPosition.Z / Level.SectorSizeUnit));
}
