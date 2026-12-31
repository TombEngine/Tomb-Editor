using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor;

/// <summary>The cameras of a flyby sequence, the flags of their cuts and freezes, and the camera that a cut jumps to.</summary>
internal static class FlybyPath
{
    internal const int FlagCameraCut = 1 << 7;
    internal const int FlagFreezeCamera = 1 << 8;

    /// <summary>
    /// Returns all flyby cameras for the given sequence, ordered by camera number.
    /// </summary>
    /// <param name="level">The level whose rooms should be scanned.</param>
    /// <param name="sequence">The flyby sequence id to collect.</param>
    /// <returns>The ordered flyby cameras that belong to the requested sequence.</returns>
    public static IReadOnlyList<FlybyCameraInstance> GetCameras(Level level, int sequence)
    {
        return [.. level.ExistingRooms
            .SelectMany(room => room.Objects.OfType<FlybyCameraInstance>())
            .Where(camera => camera.Sequence == sequence)
            .OrderBy(camera => camera.Number)];
    }

    /// <summary>
    /// Resolves the cut target for a camera by matching the camera's Timer value against later camera numbers in the sequence.
    /// </summary>
    /// <param name="cameras">Ordered flyby cameras in the active sequence.</param>
    /// <param name="cutCameraIndex">Index of the cut camera whose Timer value should be resolved.</param>
    /// <param name="targetIndex">Receives the resolved later camera index when the target is valid and unambiguous.</param>
    /// <returns><see langword="true"/> when the cut target resolves to exactly one later camera number; otherwise <see langword="false"/>.</returns>
    public static bool TryResolveCutTargetIndex(IReadOnlyList<FlybyCameraInstance> cameras, int cutCameraIndex, out int targetIndex)
    {
        targetIndex = -1;

        if (cutCameraIndex < 0 || cutCameraIndex >= cameras.Count)
            return false;

        var cutCamera = cameras[cutCameraIndex];

        if ((cutCamera.Flags & FlagCameraCut) == 0)
            return false;

        int targetNumber = cutCamera.Timer;

        for (int i = cutCameraIndex + 1; i < cameras.Count; i++)
        {
            if (cameras[i].Number != targetNumber)
                continue;

            if (targetIndex >= 0)
            {
                targetIndex = -1;
                return false;
            }

            targetIndex = i;
        }

        return targetIndex >= 0;
    }
}
