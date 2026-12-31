namespace TombIDE.Presentation.Game;

/// <summary>
/// One problem of the Game page that counts: a size that is missing from the icon, a picture that the game cannot use as it is. The problem list of the page steps through them in the order
/// of the page (F8), and the jump bar and the status bar show their number.
/// </summary>
/// <param name="SectionId">The id of the section that the problem is in (<see cref="GameSectionIds"/>).</param>
/// <param name="SlotId">The id of the image slot, or <see langword="null"/> for a problem that is not about one.</param>
/// <param name="Subject">What the problem is about ("Loading screen").</param>
/// <param name="Text">What is wrong.</param>
public sealed record GameProblem(string SectionId, string? SlotId, string Subject, string Text);
