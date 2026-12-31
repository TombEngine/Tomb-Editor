using System.Collections.Generic;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Keeps where the panels and windows of the extensions were, and which panels were open, in the settings of one program.
/// </summary>
public interface IExtensionWindowSettings
{
    /// <summary>Gets what is kept, as texts by the key of the window or panel.</summary>
    IReadOnlyDictionary<string, string> Windows { get; }

    /// <summary>
    /// Stores a text. A failure is logged, and the window opens at its first place the next time.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The text.</param>
    void SetWindow(string key, string value);
}
