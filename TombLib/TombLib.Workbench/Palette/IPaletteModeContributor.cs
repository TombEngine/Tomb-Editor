using System.Collections.Generic;

namespace TombLib.Workbench.Palette;

/// <summary>
/// Supplies palette modes to the <see cref="PaletteHost"/> when it is created, for a slice whose provider does not depend on an
/// open project. A module that activates per project calls <see cref="PaletteHost.AddMode"/> and disposes its handle instead.
/// </summary>
public interface IPaletteModeContributor
{
    /// <summary>Creates the registrations of the slice.</summary>
    /// <returns>The modes and their providers.</returns>
    IEnumerable<PaletteModeRegistration> CreateModes();
}
