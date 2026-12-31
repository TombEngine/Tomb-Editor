namespace TombEditor.Picks;

/// <summary>
/// Sent on the messenger of the program after the flyby sequence that the flyby timeline shows changed (<see cref="IPickService.SelectFlybySequence"/>).
/// </summary>
/// <param name="Previous">The sequence before the change, or <see langword="null"/> for none.</param>
/// <param name="Current">The sequence now, or <see langword="null"/> for none.</param>
public sealed record FlybySequenceChangedMessage(ushort? Previous, ushort? Current);
