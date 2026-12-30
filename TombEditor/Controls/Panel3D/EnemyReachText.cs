#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombEditor.Pathfinding;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Controls.Panel3D;

/// <summary>Says in words, below the name of a selected enemy, what the 3D view shows of the floor that it can get to and how it moves.</summary>
/// <param name="text">The texts of the program, or <see langword="null"/> for the ones of the chosen language.</param>
internal sealed class EnemyReachText(ILocalizationService? text = null)
{
    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>Describes a picture, one line for each thing that there is to say. An outdated picture has the same text, because its gray floor says it and the lines should not jump with each edit.</summary>
    /// <param name="picture">The picture.</param>
    /// <param name="selected">The selected object.</param>
    /// <returns>The lines, or <see langword="null"/> when the picture is switched off or is not about the selected object.</returns>
    public string? Describe(EnemyReachPicture picture, ObjectInstance? selected)
    {
        if (picture.State == EnemyReachState.Off || picture.Enemy is not { } enemy || enemy != selected)
            return null;

        IEnumerable<string> lines = picture.State switch
        {
            EnemyReachState.NotKnown => [Get("NotKnown")],
            EnemyReachState.DoesNotUseBoxes => [Get("DoesNotUseBoxes")],
            EnemyReachState.Building => [Get("Building")],
            EnemyReachState.BoxLimitReached => [Get("BoxLimitReached")],
            EnemyReachState.StartsInNoBox => [Get("StartsInNoBox")],
            EnemyReachState.Failed => [Get("Failed")],
            _ => DescribeReach(picture)
        };

        return string.Join('\n', lines);
    }

    private IEnumerable<string> DescribeReach(EnemyReachPicture picture)
    {
        // On the solid half of a sector over a deep pool, or on a bridge over it, an enemy that takes small steps has a box of its own.
        if (picture.Floor.SectorCount == 0)
        {
            yield return Get("ReachesNothing");
            yield break;
        }

        yield return Get(picture.IsFlipped ? "ReachFlipped" : "Reach", picture.Floor.SectorCount, picture.Floor.Rooms.Count);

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

    private string Get(string key, params object[] values)
        => _text.Format("~TombEditor.EnemyReach." + key, values);
}
