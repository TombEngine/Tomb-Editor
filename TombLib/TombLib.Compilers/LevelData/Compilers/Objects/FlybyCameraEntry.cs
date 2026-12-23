#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Objects;

/// <summary>
/// A flyby camera in the units that both compilers write: positions in whole world units with Y pointing down, angles in 65536ths of a full turn,
/// the speed in 655ths of the editor's speed. Each compiler copies these into the flyby camera of its level file.
/// </summary>
/// <param name="Position">The position of the camera.</param>
/// <param name="Target">The point the camera looks at, one sector in front of it.</param>
/// <param name="Room">The number of the room of the camera in the level file.</param>
/// <param name="Fov">The field of view.</param>
/// <param name="Roll">The roll, turned the other way.</param>
/// <param name="Timer">The timer, as the editor holds it.</param>
/// <param name="Speed">The speed.</param>
/// <param name="Sequence">The sequence the camera belongs to.</param>
/// <param name="Number">The number of the camera in its sequence.</param>
/// <param name="Flags">The flags, as the editor holds them.</param>
internal readonly record struct FlybyCameraEntry(EnginePosition Position, EnginePosition Target, int Room, ushort Fov, short Roll, ushort Timer,
    ushort Speed, ushort Sequence, ushort Number, ushort Flags)
{
    /// <summary>Gets the entry of a flyby camera.</summary>
    /// <param name="instance">The flyby camera, placed in a room.</param>
    /// <param name="room">The number of its room in the level file.</param>
    public static FlybyCameraEntry Of(FlybyCameraInstance instance, int room)
    {
        Vector3 direction = instance.GetDirection();
        Vector3 position = instance.Room.WorldPos + instance.Position;
        ushort rollTo65536 = (ushort)(65536 - Math.Round(Math.Max(0, Math.Min(ushort.MaxValue, instance.Roll * (65536.0 / 360.0)))));

        var target = new EnginePosition(
            (int)Math.Round(position.X + Level.SectorSizeUnit * direction.X),
            (int)-Math.Round(position.Y + Level.SectorSizeUnit * direction.Y),
            (int)Math.Round(position.Z + Level.SectorSizeUnit * direction.Z));

        return new FlybyCameraEntry(
            new EnginePosition((int)Math.Round(position.X), (int)Math.Round(-position.Y), (int)Math.Round(position.Z)),
            target,
            room,
            (ushort)Math.Round(Math.Max(0, Math.Min(ushort.MaxValue, instance.Fov * (65536.0 / 360.0)))),
            unchecked((short)rollTo65536),
            (ushort)instance.Timer,
            (ushort)Math.Round(Math.Max(0, Math.Min(ushort.MaxValue, instance.Speed * 655.0f))),
            instance.Sequence,
            instance.Number,
            instance.Flags);
    }

    /// <summary>Warns about each camera whose number its sequence has already given another camera.</summary>
    /// <param name="cameras">The sequence and number of each camera as the level file stores them, sorted by sequence and then by number.</param>
    /// <param name="reporter">Takes the warnings.</param>
    public static void ReportDuplicates(IEnumerable<(int Sequence, int Number)> cameras, IProgressReporter reporter)
    {
        int lastSequence = -1;
        int lastNumber = -1;

        foreach ((int sequence, int number) in cameras)
        {
            if (sequence != lastSequence)
            {
                lastSequence = sequence;
                lastNumber = -1;
            }

            if (number == lastNumber)
                reporter.ReportWarn("Warning: flyby sequence " + sequence + " has duplicated camera with ID " + lastNumber);

            lastNumber = number;
        }
    }
}
