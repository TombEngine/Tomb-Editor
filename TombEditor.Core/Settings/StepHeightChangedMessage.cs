namespace TombEditor.Settings;

/// <summary>
/// Sent on the messenger of the program after a command moved the step height of the settings (<see cref="GeneralSettings.StepHeight"/>) one step up or down, also when it was at
/// the end already.
/// </summary>
/// <param name="Previous">The step height before, in level units.</param>
/// <param name="Current">The step height now, in level units.</param>
public sealed record StepHeightChangedMessage(int Previous, int Current);
