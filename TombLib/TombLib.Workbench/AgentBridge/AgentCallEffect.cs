namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// What one call of an agent would do now that neither the command nor its arguments say, such as the full path of the program that it starts or of the file that it writes
/// (<see cref="AgentBridgeOptions.DescribeCall"/>).
/// </summary>
/// <param name="Text">The effect in the language of the program, one line for each fact, which the approval question shows; or <see langword="null"/> when this call does nothing worth naming.</param>
/// <param name="AsksInAuto">
/// <see langword="true"/> when the user is asked about this call although the mode of the tool runs the command without a question. Full control asks about nothing
/// (<see cref="AgentBridgeOptions.IsFullControl"/>).
/// </param>
/// <remarks>
/// An approval for the session covers the calls of a described command with the same text alone, so the user is asked again once the program, the file or the change is another one.
/// </remarks>
public sealed record AgentCallEffect(string? Text, bool AsksInAuto = false);
