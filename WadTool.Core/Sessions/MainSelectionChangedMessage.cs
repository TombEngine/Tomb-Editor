namespace WadTool.Sessions;

/// <summary>
/// Sent on the messenger of WadTool after the main selection changed: it was set, or a wad that replaced the one it named does not hold its object.
/// </summary>
/// <param name="Previous">The selection before, or <see langword="null"/> when nothing was selected.</param>
/// <param name="Current">The selection now, or <see langword="null"/> when nothing is selected.</param>
public sealed record MainSelectionChangedMessage(MainSelection? Previous, MainSelection? Current);
