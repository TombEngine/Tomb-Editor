namespace TombLib.Updates;

/// <summary>
/// The outcome of the registration of one file type for a copy of the suite.
/// </summary>
/// <param name="Extension">The extension with its leading dot.</param>
/// <param name="Result">How the registration ended.</param>
/// <param name="Detail">The reason of the operating system for <see cref="SuiteFileTypeResult.Failed"/>, otherwise <see langword="null"/>.</param>
public sealed record SuiteFileTypeOutcome(string Extension, SuiteFileTypeResult Result, string? Detail = null)
{
    /// <summary>
    /// Gets a value indicating whether the copy opens the file type now.
    /// </summary>
    public bool IsInEffect
        => Result is SuiteFileTypeResult.Registered or SuiteFileTypeResult.AlreadyRegistered;
}
