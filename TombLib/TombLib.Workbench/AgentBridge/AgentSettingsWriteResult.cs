namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// How a write of the suite settings file of the agents ended.
/// </summary>
/// <param name="IsSaved">Whether the file holds the change now.</param>
/// <param name="Reason">
/// Why nothing was written (the file is damaged or of a newer version, in use, or cannot be written), or <see langword="null"/> when it was. It is technical
/// detail for the log and for a message that names it, not a sentence of its own.
/// </param>
public sealed record AgentSettingsWriteResult(bool IsSaved, string? Reason = null)
{
    /// <summary>Gets the result of a write that went through.</summary>
    public static AgentSettingsWriteResult Saved { get; } = new(true);
}
