using System.Collections.Generic;
using TombLib.Updates;

namespace TombLib.WPF.Controls.FileTypes;

/// <summary>
/// The file types of the suite as the current user has them, and the registration of this copy of the suite for them.
/// </summary>
public interface IFileTypesService
{
    /// <summary>
    /// Finds the program that opens each file type of the suite now, and whether it is this copy.
    /// </summary>
    /// <returns>One status for each file type.</returns>
    IReadOnlyList<SuiteFileTypeStatus> GetStatuses();

    /// <summary>
    /// Registers this copy of the suite as the program that opens file types, for the current user and without administrator rights.
    /// </summary>
    /// <param name="extensions">The extensions to register, with their leading dot.</param>
    /// <returns>One outcome for each file type that was asked for.</returns>
    IReadOnlyList<SuiteFileTypeOutcome> Register(IEnumerable<string> extensions);
}
