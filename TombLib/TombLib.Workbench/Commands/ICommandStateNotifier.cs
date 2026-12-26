namespace TombLib.Workbench.Commands;

/// <summary>
/// Tells the surfaces that the state of a command changed, which is all a slice needs from the <see cref="CommandHost"/> to keep
/// the availability, check mark and title of its commands current.
/// </summary>
/// <remarks>
/// The host hands itself over as this interface when it asks an <see cref="ICommandContributor"/> for its commands, so a contributor
/// never resolves the host from the container (the host's own factory is the one that resolves contributors).
/// </remarks>
public interface ICommandStateNotifier
{
    /// <summary>
    /// Tells the surfaces that the state of a command changed, such as its availability, check mark or title.
    /// </summary>
    /// <param name="commandId">The command that changed, or <see langword="null"/> when any may have changed.</param>
    void RaiseCommandStateChanged(string? commandId = null);
}
