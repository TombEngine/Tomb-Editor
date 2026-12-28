#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData;

/// <summary>
/// The settings of the two levels between which objects and rooms move, for <see cref="DependentLevelSettings.Copy"/> and <see cref="ObjectInstance.CopyDependentLevelSettings"/>. One
/// instance serves all objects and rooms that move together, so that they agree on the new flyby sequences.
/// </summary>
public class CopyDependentLevelSettingsArgs
{
    /// <summary>Gets the settings that receive what is missing.</summary>
    public LevelSettings DestinationLevelSettings { get; }

    /// <summary>Gets the settings of the level that the objects and the rooms come from.</summary>
    public LevelSettings SourceLevelSettings { get; }

    /// <summary>Gets a value indicating whether data that the destination has already is used instead of being added once more.</summary>
    public bool UnifyData { get; }

    private Dictionary<ushort, ushort> FlyBySequenceReassociation { get; } = new Dictionary<ushort, ushort>();
    private readonly HashSet<ushort> UsedFlyBySequences = new HashSet<ushort>();

    /// <summary>Initializes a new instance of the <see cref="CopyDependentLevelSettingsArgs"/> class.</summary>
    /// <param name="oldInstances">The objects that the destination level has already, whose flyby sequences are in use, or <see langword="null"/>.</param>
    /// <param name="destinationLevelSettings">The settings that receive what is missing.</param>
    /// <param name="sourceLevelSettings">The settings of the level that the objects and the rooms come from.</param>
    /// <param name="unifyData">Whether data that the destination has already is used instead of being added once more.</param>
    public CopyDependentLevelSettingsArgs(IEnumerable<ObjectInstance>? oldInstances, LevelSettings destinationLevelSettings, LevelSettings sourceLevelSettings, bool unifyData)
    {
        DestinationLevelSettings = destinationLevelSettings;
        SourceLevelSettings = sourceLevelSettings;
        UnifyData = unifyData;

        if (oldInstances != null)
            foreach (var flyBys in oldInstances.OfType<FlybyCameraInstance>())
                UsedFlyBySequences.Add(flyBys.Sequence);
    }

    /// <summary>Gets the flyby sequence of the destination level for a sequence of the source level: the same number, unless it is in use or too high for the engine.</summary>
    /// <param name="sequenceId">The sequence of the source level.</param>
    /// <returns>The sequence of the destination level, the same one for each call with this sequence.</returns>
    public ushort ReassociateFlyBySequence(ushort sequenceId)
    {
        // Is that sequence already assigned to a new sequence Id?
        ushort result;
        if (FlyBySequenceReassociation.TryGetValue(sequenceId, out result))
            return result;

        // Find unused sequence ID; the lowest one is also the best for an engine that has few of them
        if (!UsedFlyBySequences.Contains(sequenceId) && sequenceId <= DestinationLevelSettings.Engine.Cameras.MaxFlybySequence)
            result = sequenceId;
        else
        {
            result = 0;
            while (UsedFlyBySequences.Contains(result))
                result = checked((ushort)(result + 1));
        }

        // Assign and return ID
        UsedFlyBySequences.Add(result);
        FlyBySequenceReassociation.Add(sequenceId, result);
        return result;
    }
}
