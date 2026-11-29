namespace TombIDE.Presentation.Game;

/// <summary>
/// What the view of the Game page is asked to bring into view: a section (a jump of the jump bar, a Command Center entry), a slot of the images, or a control of a section that takes the
/// keyboard focus (the first control of the bars of the splash screen). The page holds it until the view has done it, so that a request made while another page was shown is not lost.
/// </summary>
/// <param name="SectionId">The id of the section (<see cref="GameSectionIds"/>).</param>
/// <param name="SlotId">The id of the slot, or <see langword="null"/>.</param>
/// <param name="FocusBars">Whether the first control of the bars of the splash screen takes the keyboard focus.</param>
public sealed record GameScrollRequest(string SectionId, string? SlotId = null, bool FocusBars = false);
