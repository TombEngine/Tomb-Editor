#nullable enable

using TombLib.LevelData;

namespace WadTool.Services;

/// <summary>Sent on the messenger of WadTool after another reference level was loaded, or the reference level was unloaded (<see cref="IReferenceLevelService"/>).</summary>
/// <param name="Previous">The level before, or <see langword="null"/> when none was loaded.</param>
/// <param name="Current">The level now, or <see langword="null"/> when none is loaded.</param>
public sealed record ReferenceLevelChangedMessage(Level? Previous, Level? Current);
