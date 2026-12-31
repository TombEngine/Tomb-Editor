#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks for trigger volumes in a level whose game has none. They stay in a TombEngine level whose game version is changed, and the compiler leaves them out.
/// </summary>
/// <remarks>Each volume is a finding of its own, so that each one can be found and deleted. They do no harm, so they are information.</remarks>
public sealed class UselessVolumesCheck : ILevelCheck
{
    private static readonly FindingFormat s_useless = new("Volumes.Useless", "The volume does nothing, because {0} has no volumes. The compiler leaves it out.");
    private static readonly FindingFormat s_delete = new("Volumes.Delete", "Delete it. Only TombEngine levels have volumes.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "volumes";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Volumes.Name", "Volumes without a use");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Volumes.Description",
        "Looks for trigger volumes in a level whose game has none.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        if (level.Settings.Engine.Objects.HasVolumes)
            return [];

        FindingText message = s_useless.With(level.Settings.Engine.Name);

        return level.ExistingRooms.SelectMany(static room => room.Objects.OfType<VolumeInstance>())
            .Select(volume => new LevelFinding(CheckId, LevelFindingSeverity.Information, volume.Room, volume.SectorPosition, message, s_delete) { Object = volume });
    }
}
