using System;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Shows how far the commands are that take long (<see cref="CommandRun.Progress"/>).
/// </summary>
public interface ICommandProgressWindows
{
    /// <summary>
    /// Begins a run, on the UI thread. Nothing is shown until the command reports for the first time.
    /// </summary>
    /// <param name="entry">The command.</param>
    /// <param name="cancel">Cancels the run. It is called on the UI thread when the user wants that.</param>
    /// <returns>What takes the reports of the run on any thread, until it is disposed of.</returns>
    ICommandProgressWindow Begin(ExtensionCommandEntry entry, Action cancel);
}

/// <summary>
/// Takes the reports of one run. Disposing of it closes what it shows.
/// </summary>
public interface ICommandProgressWindow : IProgress<CommandProgress>, IDisposable;
