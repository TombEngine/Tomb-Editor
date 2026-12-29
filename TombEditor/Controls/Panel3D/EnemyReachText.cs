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
    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>Describes a picture, one line for each thing that there is to say. An outdated picture has the same text, because its gray floor says it and the lines should not jump with each edit.</summary>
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

        return string.Join('\n', lines);
    }

    private IEnumerable<string> DescribeReach(EnemyReachPicture picture, ISelectionService selection, string name)
    {
        // On the solid half of a sector over a deep pool, or on a bridge over it, an enemy that takes small steps has a box of its own.
        if (picture.Floor.SectorCount == 0)
        {
            yield return Get("ReachesNothing", name);
            yield break;
        }

        yield return Get(picture.IsFlipped ? "ReachFlipped" : "Reach", name, picture.Floor.SectorCount, picture.Floor.Rooms.Count);

        if (DescribeSelection(picture, selection) is { } answer)
            yield return answer;

        if (picture.Movement is not { Limits: { } limits } movement)
            yield break;

        yield return DescribeSteps(limits, picture.Floor);

        if (limits.Habitat == EnemyHabitat.Air && picture.Floor.HasWater)
            yield return Get("FliesThroughWater");

        if (limits.AvoidsBoxFlag)
            yield return Get("AvoidsBoxFlag");

        // One that avoids such sectors can still stand on one.
        if (picture.Floor.Rooms.Any(static room => room.BoxGround.Count > 0))
            yield return Get(EngineSpec.OfOrUnknown(picture.GameVersion).Enemies.BoxFlagBlocksFromStart ? "BoxFlagBlocked" : "BoxFlagOpen");

        if (movement.Varies)
            yield return Get("Varies");

        if (picture.MissesLinks)
            yield return Get("MissesLinks");
    }

    private string DescribeSteps(EnemyLimits limits, EnemyReachFloor floor)
    {
        if (limits.Habitat == EnemyHabitat.Air)
            return Get("Flies");

        // One that was put on dry land by mistake has its place there marked.
        if (limits.Habitat == EnemyHabitat.Water)
            return Get(!floor.HasWater ? "SwimsOnLand" : floor.HasDryLand ? "SwimsBesideLand" : "Swims");

        // The table does not tell whether an enemy of land and water crosses the shore: for the crocodile of TR4 the order of the rooms decides it too.
        EnemySteps steps = EnemySteps.Of(limits);
        string key = limits.Habitat != EnemyHabitat.LandAndWater ? "Steps" : floor.HasWater && floor.HasDryLand ? "StepsAndSwims" : "StepsOnLand";
        List<string> parts = [Get(key, InClicks(steps.Up), InClicks(steps.Down))];

        if (limits.Jumps)
            parts.Add(Get("Jumps"));

        if (limits.UsesMonkeySwings)
            parts.Add(Get("MonkeySwings"));

        return string.Join(", ", parts) + ".";
    }

    private static string InClicks(int height)
        => (height / (float)Level.FullClickHeight).ToString("0.##", CultureInfo.CurrentCulture);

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
