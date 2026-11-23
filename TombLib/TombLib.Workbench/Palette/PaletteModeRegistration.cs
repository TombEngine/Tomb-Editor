using Nickelony.Toolkit.QuickPick;

namespace TombLib.Workbench.Palette;

/// <summary>
/// A provider offered under a row of the <see cref="PaletteModes"/> table.
/// </summary>
/// <param name="Mode">The row of the table.</param>
/// <param name="Provider">The provider that lists and accepts the items of the mode.</param>
public sealed record PaletteModeRegistration(PaletteMode Mode, IQuickPickProvider Provider);
