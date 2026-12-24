#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Cameras;

/// <summary>Says which flyby cameras of a level the game has no room for. The compilers write them all the same.</summary>
public static class FlybyLimits
{
    private const int TrackingCameraFlag = 1 << 3;

    /// <summary>Says what is wrong with the number of a flyby sequence.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="sequence">The number of the sequence.</param>
    /// <returns>A text, or <see langword="null"/> when the game has room for the sequence.</returns>
    public static string? DescribeSequence(LevelSettings settings, int sequence)
    {
        EngineSpec engine = settings.Engine;

        return sequence <= engine.Cameras.MaxFlybySequence
            ? null
            : $"The flyby sequence {sequence} is above {engine.Cameras.MaxFlybySequence}, the highest that {engine.Name} has room for. The game keeps other data of its own in that place, so another sequence may play instead, or none, or something else may break. It may still play right when it is the first one of the level. "
                + $"Give its cameras a sequence from 0 to {engine.Cameras.MaxFlybySequence}.";
    }

    /// <summary>Lists what is wrong with the flyby cameras of a level.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="cameras">All flyby cameras of the level.</param>
    /// <returns>A text for each fault.</returns>
    public static IEnumerable<string> Describe(LevelSettings settings, IReadOnlyCollection<FlybyCameraInstance> cameras)
    {
        CameraRules rules = settings.Engine.Cameras;

        if (cameras.Count > rules.MaxFlybyCameras)
            yield return $"Level has {cameras.Count} flyby cameras, but {settings.Engine.Name} has room for {rules.MaxFlybyCameras}. The others change other data of the game, which may crash. Take some cameras out.";

        foreach (IGrouping<ushort, FlybyCameraInstance> sequence in cameras.GroupBy(static camera => camera.Sequence).OrderBy(static group => group.Key))
        {
            if (DescribeSequence(settings, sequence.Key) is { } wrongNumber)
                yield return wrongNumber;

            int count = sequence.Count();

            if (count > rules.MaxTrackingFlybyCameras && (sequence.MinBy(static camera => camera.Number)?.Flags & TrackingCameraFlag) != 0)
            {
                yield return $"The flyby sequence {sequence.Key} has {count} cameras, but {settings.Engine.Name} has room for {rules.MaxTrackingFlybyCameras} when the first camera has the flag \"{FlybyFlagNames.Of(3, settings.GameVersion)}\". "
                    + "The others change other data of the game, which may crash. Take some cameras out, or turn the flag off.";
            }
        }
    }
}
