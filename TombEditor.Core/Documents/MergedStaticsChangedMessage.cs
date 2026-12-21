namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after the list of static meshes that are merged into the geometry of
/// the rooms changed.
/// </summary>
public sealed record MergedStaticsChangedMessage : ILevelChange;
