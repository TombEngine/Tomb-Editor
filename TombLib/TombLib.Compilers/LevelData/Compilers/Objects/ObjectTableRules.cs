#nullable enable

namespace TombLib.LevelData.Compilers.Objects;

/// <summary>
/// The points where the compilers number the objects of the level file differently. <see cref="CameraTables"/> holds what they share. The classic
/// engines keep sinks in the camera list, after the cameras; TombEngine has a list of sinks of its own.
/// </summary>
internal sealed class ObjectTableRules
{
    private ObjectTableRules(bool sinksFollowCameras)
        => SinksFollowCameras = sinksFollowCameras;

    /// <summary>Gets the rules of the classic compiler: sinks are numbered after the cameras.</summary>
    public static ObjectTableRules Classic { get; } = new(sinksFollowCameras: true);

    /// <summary>Gets the rules of the TombEngine compiler: sinks are numbered from 0.</summary>
    public static ObjectTableRules TombEngine { get; } = new(sinksFollowCameras: false);

    /// <summary>Gets whether the numbers of the sinks follow those of the cameras, as one list of the level file holds both.</summary>
    public bool SinksFollowCameras { get; }
}
