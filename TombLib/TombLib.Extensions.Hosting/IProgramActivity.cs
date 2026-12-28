namespace TombLib.Extensions.Hosting;

/// <summary>
/// Tells whether a program is in the middle of something that no other command may come into. A program registers its own; one without it lets the extensions run its commands at any time.
/// </summary>
public interface IProgramActivity
{
    /// <summary>
    /// Gets why the program can run no command for an extension now. It is asked on the UI thread, right before the command starts.
    /// </summary>
    /// <returns>The reason in the language of the user, or <see langword="null"/> when a command can run.</returns>
    string? GetBusyReason();
}
