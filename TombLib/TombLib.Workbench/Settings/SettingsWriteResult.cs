namespace TombLib.Workbench.Settings;

/// <summary>
/// How a write of a setting ended.
/// </summary>
public enum SettingsWriteOutcome
{
    /// <summary>
    /// The value is written and in force.
    /// </summary>
    Saved = 0,

    /// <summary>
    /// The value is not allowed by the validation of its setting, or has the wrong type; nothing was written.
    /// </summary>
    Invalid = 1,

    /// <summary>
    /// The setting does not allow the scope, or no project file exists for the project scope; nothing was written.
    /// </summary>
    ScopeNotAvailable = 2,

    /// <summary>
    /// The file could not be read when it was loaded (a hand edit left it broken), so it is kept as it is and nothing was written.
    /// </summary>
    Rejected = 3,

    /// <summary>
    /// The write failed (read-only folder, disk error, the file changed meanwhile); nothing is in force.
    /// </summary>
    Failed = 4
}

/// <summary>
/// The result of a write of a setting.
/// </summary>
/// <param name="Outcome">How the write ended.</param>
/// <param name="Reason">A sentence that says why it did not succeed, or <see langword="null"/> when it did.</param>
public sealed record SettingsWriteResult(SettingsWriteOutcome Outcome, string? Reason = null)
{
    /// <summary>
    /// Gets a value that says whether the value is written.
    /// </summary>
    public bool Succeeded => Outcome == SettingsWriteOutcome.Saved;
}
