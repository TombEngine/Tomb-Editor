namespace TombLib.Workbench.Keys;

/// <summary>
/// A store of key overrides that can be told that the key service refused its file, and then refuses every save until the key service accepts a reload of the file, so the file stays as the user wrote it.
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
    /// Marks the file as refused by the key service, so saves are refused, whatever loads of the file happen meanwhile, until <see cref="LiftRejection"/>. It ends the reload that it judges.
    /// </summary>
    /// <param name="reason">Why the file was refused.</param>
    void Reject(string reason);

    /// <summary>
    /// Takes the mark of <see cref="Reject"/> away, because the key service accepted a reload of the file. A refusal of the store itself (a file that cannot be read) is lifted by the next load that reads it.
    /// </summary>
    void LiftRejection();

    /// <summary>
    /// Tells the store that a reload ended with no verdict of the key service (it was canceled, or it failed): saves are judged again by the refusal that was in force before the reload, if any. Every reload ends
    /// in exactly one of <see cref="Reject"/>, <see cref="LiftRejection"/> and this.
    /// </summary>
    void AbandonReload();
}
