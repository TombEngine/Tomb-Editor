#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombEditor.Pathfinding;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Controls.Panel3D;

/// <summary>Says in words what the 3D view shows of the floor that an enemy can get to: whose floor it is, how that enemy moves, and whether it can get to what is selected.</summary>
/// <param name="text">The texts of the program, or <see langword="null"/> for the ones of the chosen language.</param>
internal sealed class EnemyReachText(ILocalizationService? text = null)
{
    // A step that is larger than any room is no limit.
    private const int AnyHeight = 20 * (int)Level.SectorSizeUnit;

    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>Describes a picture, one line for each thing that there is to say.</summary>
    /// <param name="picture">The picture.</param>
    /// <param name="selection">What is selected in the level of the picture.</param>
    /// <returns>The lines, or <see langword="null"/> while the picture is switched off.</returns>
    public string? Describe(EnemyReachPicture picture, ISelectionService selection)
    {
        if (picture.State == EnemyReachState.Off)
            return null;

        if (picture.Enemy is not { } enemy)
            return Get("NoEnemy");

        string name = enemy.ItemType.MoveableId.ShortName(picture.GameVersion) + enemy.GetScriptIDOrName();

        IEnumerable<string> lines = picture.State switch
        {
            EnemyReachState.NotKnown => [Get("NotKnown", name)],
            EnemyReachState.DoesNotUseBoxes => [Get("DoesNotUseBoxes", name)],
            EnemyReachState.Building => [Get("Building", name)],
            EnemyReachState.BoxLimitReached => [Get("BoxLimitReached", name)],
            EnemyReachState.StartsInNoBox => [Get("StartsInNoBox", name)],
            EnemyReachState.Failed => [Get("Failed", name)],
            _ => DescribeReach(picture, selection, name)
        };

        return string.Join('\n', lines.Prepend(picture.IsOutdated ? Get("Outdated") : null).Where(static line => line is not null));
    }

    private IEnumerable<string> DescribeReach(EnemyReachPicture picture, ISelectionService selection, string name)
    {
        yield return Get(picture.IsFlipped ? "ReachFlipped" : "Reach", name, picture.Floor.SectorCount, picture.Floor.Rooms.Count);

        if (DescribeSelection(picture, selection) is { } answer)
            yield return answer;

        if (picture.Movement is not { Limits: { } limits } movement)
            yield break;

        yield return DescribeSteps(limits);

        // These zones join boxes by steps of one click, and an enemy does not leave its zone.
        if (limits is { Habitat: EnemyHabitat.Land, Zone: EnemyZone.Skeleton or EnemyZone.Basic, SearchesEveryBox: false } && Math.Max(limits.StepUp, limits.Drop) > Level.FullClickHeight)
            yield return Get("LargeSteps");

        if (limits.Habitat == EnemyHabitat.Air)
            yield return Get("FliesThroughWater");

        if (limits.AvoidsBoxFlag)
            yield return Get("AvoidsBoxFlag");
        else if (picture.Floor.Rooms.Any(static room => room.BoxGround.Count > 0))
            yield return Get(EngineSpec.OfOrUnknown(picture.GameVersion).Enemies.BoxFlagBlocksFromStart ? "BoxFlagBlocked" : "BoxFlagOpen");

        if (movement.Varies)
            yield return Get("Varies");

        if (picture.MissesLinks)
            yield return Get("MissesLinks");
    }

    private string DescribeSteps(EnemyLimits limits)
    {
        if (limits.Habitat is EnemyHabitat.Air or EnemyHabitat.Water)
            return Get(limits.Habitat == EnemyHabitat.Air ? "Flies" : "Swims");

        List<string> parts = [Get("Steps", DescribeHeight(limits.StepUp), DescribeHeight(limits.Drop))];

        if (limits.Jumps)
            parts.Add(Get("Jumps"));

        if (limits.UsesMonkeySwings)
            parts.Add(Get("MonkeySwings"));

        if (limits.Habitat == EnemyHabitat.LandAndWater)
            parts.Add(Get("LandAndWater"));

        return string.Join(", ", parts) + ".";
    }

    private string DescribeHeight(int height)
        => height >= AnyHeight ? Get("AnyHeight") : (height / (float)Level.FullClickHeight).ToString("0.##", CultureInfo.CurrentCulture);

    // Whether the enemy can get to the sectors or to the object that was selected last.
    private string? DescribeSelection(EnemyReachPicture picture, ISelectionService selection)
    {
        if (selection.LastKind == LastSelectionType.Sector && selection.Room is { } room && selection.Sectors.Region.Count > 0)
        {
            EnemyReachCount count = picture.Count(room, selection.Sectors.Region.SectorsWidened());

            return count switch
            {
                { Sectors: 1 } => Describe(count, Get("SelectedSector")),
                { OnlyThroughBoxSectors: > 0 } => Get("SelectedSectorsBox", count.Reached, count.Sectors, count.OnlyThroughBoxSectors),
                _ => Get("SelectedSectors", count.Reached, count.Sectors)
            };
        }

        if (selection.LastKind != LastSelectionType.SpatialObject || selection.Object == picture.Enemy || selection.Object is not PositionBasedObjectInstance { Room: { } place } goal || goal is ObjectGroup)
            return null;

        return Describe(picture.Count(place, [goal.SectorPosition]), goal.ToShortString());
    }

    private string Describe(EnemyReachCount count, string goal)
        => Get(count switch
        {
            { WithoutBox: > 0 } => "GoalWithoutBox",
            { Reached: 0 } => "GoalNotReached",
            { OnlyThroughBoxSectors: > 0 } => "GoalThroughBox",
            _ => "GoalReached"
        }, goal);

    private string Get(string key, params object[] values)
        => _text.Format("~TombEditor.EnemyReach." + key, values);
}
