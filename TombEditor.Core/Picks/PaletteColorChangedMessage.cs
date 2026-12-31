using TombLib.Utils;

namespace TombEditor.Picks;

/// <summary>
/// Sent on the messenger of the program after the color last used from the palette changed (<see cref="IPickService.UsePaletteColor"/>).
/// </summary>
/// <param name="Previous">The color before the change.</param>
/// <param name="Current">The color after the change.</param>
public sealed record PaletteColorChangedMessage(ColorC Previous, ColorC Current);
