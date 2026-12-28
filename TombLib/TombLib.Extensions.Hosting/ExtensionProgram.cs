using System;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Tells the extensions about the program: what it is, when the user can work with it and when it ends.
/// </summary>
/// <param name="environment">Names the program.</param>
/// <param name="notices">Calls the extensions.</param>
public sealed class ExtensionProgram(ExtensionEnvironment environment, ExtensionNotices notices) : IProgram
{
    /// <inheritdoc />
    public event Action? Ready;

    /// <inheritdoc />
    public event Action? Ending;

    /// <inheritdoc />
    public string Id => environment.ProgramId;

    /// <inheritdoc />
    public string Name => environment.ProgramName;

    /// <summary>Gets whether the main window was shown.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Tells the extensions that the main window is shown. The program calls it once.</summary>
    public void AnnounceReady()
    {
        IsReady = true;
        notices.Raise(Ready, static handler => handler());
    }

    /// <summary>Tells the extensions that the user has closed the program, while the UI thread still runs. The program calls it once.</summary>
    public void AnnounceEnding()
        => notices.Raise(Ending, static handler => handler());
}
