using System;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Tells the host of the extensions whether the program is dark. A program without themes has none.
/// </summary>
public interface IProgramTheme
{
    /// <summary>Raised on the UI thread after another theme was applied, which can be as dark as the one before.</summary>
    event Action? Changed;

    /// <summary>Gets a value indicating whether the program shows light text on a dark ground.</summary>
    bool IsDark { get; }
}
