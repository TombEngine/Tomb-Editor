using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// Puts pasted flyby cameras into a sequence of the level, where they continue the numbers of the cameras that are there.
/// </summary>
internal static class FlybyPasteNumbering
{
    /// <summary>
    /// Moves pasted cameras into a sequence and numbers them on from its last camera, in the order of the numbers that they were copied with. A camera cut to another pasted camera cuts to
    /// the new number of that camera.
    /// </summary>
    /// <param name="level">The level, which does not hold the cameras yet.</param>
    /// <param name="sequence">The sequence.</param>
    /// <param name="cameras">The pasted cameras.</param>
    public static void ContinueSequence(Level level, ushort sequence, IEnumerable<FlybyCameraInstance> cameras)
    {
        IReadOnlyList<FlybyCameraInstance> existing = FlybyPath.GetCameras(level, sequence);
        List<FlybyCameraInstance> pasted = [.. cameras.OrderBy(static camera => camera.Number)];

        int nextNumber = existing.Count > 0 ? existing[^1].Number + 1 : 0;
        var newNumbers = new Dictionary<ushort, ushort>();

        foreach (FlybyCameraInstance camera in pasted)
        {
            var newNumber = (ushort)nextNumber++;

            newNumbers[camera.Number] = newNumber;
            camera.Sequence = sequence;
            camera.Number = newNumber;
        }

        foreach (FlybyCameraInstance camera in pasted)
        {
            if ((camera.Flags & FlybyPath.FlagCameraCut) != 0 && newNumbers.TryGetValue((ushort)camera.Timer, out ushort newTarget))
                camera.Timer = (short)newTarget;
        }
    }
}
