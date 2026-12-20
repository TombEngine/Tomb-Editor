#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor;

internal static class FlybyPath
{
    internal const int FlagCameraCut = 1 << 7;

    public static IReadOnlyList<FlybyCameraInstance> GetCameras(Level level, int sequence)
    {
        return [.. level.ExistingRooms
            .SelectMany(room => room.Objects.OfType<FlybyCameraInstance>())
            .Where(camera => camera.Sequence == sequence)
            .OrderBy(camera => camera.Number)];
    }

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
