#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Compilers.Objects;

/// <summary>
/// The numbers that a compiled level gives its cameras, flyby cameras and sinks: the index of each in its list of the level file, which triggers and
/// scripts use. Each table lists its objects in the order of the rooms and of the objects in a room.
/// </summary>
internal sealed class CameraTables
{
    private CameraTables(Dictionary<CameraInstance, int> cameras, Dictionary<FlybyCameraInstance, int> flybyCameras, Dictionary<SinkInstance, int> sinks)
    {
        Cameras = cameras;
        FlybyCameras = flybyCameras;
        Sinks = sinks;
    }

    /// <summary>Gets the number of each camera, from 0.</summary>
    public IReadOnlyDictionary<CameraInstance, int> Cameras { get; }

    /// <summary>Gets the number of each flyby camera, from 0, in the order of the rooms (not of the sequences).</summary>
    public IReadOnlyDictionary<FlybyCameraInstance, int> FlybyCameras { get; }

    /// <summary>Gets the number of each sink: from 0, or after the cameras where <see cref="ObjectTableRules.SinksFollowCameras"/> says so.</summary>
    public IReadOnlyDictionary<SinkInstance, int> Sinks { get; }

    /// <summary>Numbers the cameras, flyby cameras and sinks of the rooms that the level file holds.</summary>
    /// <param name="rooms">The rooms in the order of the level file; they are read twice.</param>
    /// <param name="rules">The rules of the compiler.</param>
    public static CameraTables Collect(IEnumerable<Room> rooms, ObjectTableRules rules)
    {
        var cameras = new Dictionary<CameraInstance, int>(ReferenceEqualityComparer.Instance);
        var flybyCameras = new Dictionary<FlybyCameraInstance, int>(ReferenceEqualityComparer.Instance);
        var sinks = new Dictionary<SinkInstance, int>(ReferenceEqualityComparer.Instance);

        foreach (Room room in rooms)
        {
            foreach (CameraInstance camera in room.Objects.OfType<CameraInstance>())
                cameras.Add(camera, cameras.Count);

            foreach (FlybyCameraInstance flybyCamera in room.Objects.OfType<FlybyCameraInstance>())
                flybyCameras.Add(flybyCamera, flybyCameras.Count);
        }

        int firstSink = rules.SinksFollowCameras ? cameras.Count : 0;

        foreach (Room room in rooms)
        {
            foreach (SinkInstance sink in room.Objects.OfType<SinkInstance>())
                sinks.Add(sink, firstSink + sinks.Count);
        }

        return new CameraTables(cameras, flybyCameras, sinks);
    }

    /// <summary>Gets the sector of its room that a sink is in, whose box the level files store with the sink.</summary>
    /// <param name="sink">The sink.</param>
    public static VectorInt2 SectorOf(SinkInstance sink)
        => new((int)Math.Floor(sink.Position.X / Level.SectorSizeUnit), (int)Math.Floor(sink.Position.Z / Level.SectorSizeUnit));
}
