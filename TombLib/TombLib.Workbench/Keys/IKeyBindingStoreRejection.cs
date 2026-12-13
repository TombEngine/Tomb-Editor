namespace TombLib.Workbench.Keys;

/// <summary>
/// A store of key overrides that can be told that the key service refused its file, and then refuses every save until the file is read again, so the file stays as the user wrote it.
/// </summary>
/// <remarks>
/// The key service refuses a file that parses but that it cannot apply (a key that two commands claim, two entries for one command, a prefix conflict, a schema version that it does not read).
/// <see cref="WorkbenchKeyBindings"/> then starts with the default keys over an empty document, tells the store through <see cref="Reject"/>, and exposes the reason
/// (<see cref="WorkbenchKeyBindings.RejectionReason"/>).
/// </remarks>
public interface IKeyBindingStoreRejection
{
    /// <summary>Gets why the file was refused, or <see langword="null"/> while it is in use.</summary>
    string? RejectionReason { get; }

    /// <summary>
    /// Marks the file as refused, so saves are refused until the next load reads it.
    /// </summary>
    /// <param name="reason">Why the file was refused.</param>
    void Reject(string reason);
}
