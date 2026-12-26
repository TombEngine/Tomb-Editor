using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Sent on the messenger of the program right after new settings were applied to the level of the current level session (<see cref="ILevelDocument.UpdateLevelSettings"/>),
/// before the changed parts are announced one by one, such as <see cref="LoadedWadsChangedMessage"/>, and before <see cref="LevelSettingsReplacedMessage"/>. The services of the
/// session that follow the settings as a whole hear it on the channel of the session.
/// </summary>
/// <param name="Previous">The settings that the level had before.</param>
/// <param name="Current">The settings that the level has now.</param>
/// <param name="Changes">The parts of the settings that differ between the two.</param>
/// <param name="ChangedObjects">The objects of the level that the apply changed: imported geometry whose model the new settings no longer hold lost it. Empty when none.</param>
public sealed record LevelSettingsAppliedMessage(LevelSettings Previous, LevelSettings Current, LevelSettingsChanges Changes, IReadOnlyList<ObjectInstance> ChangedObjects);
