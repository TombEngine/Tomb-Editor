namespace TombLib.Updates;

/// <summary>
/// How the registration of one file type for a copy of the suite ended.
/// </summary>
public enum SuiteFileTypeResult
{
    /// <summary>The copy opens the file type now, and the registration was written.</summary>
    Registered,

    /// <summary>The copy opened the file type already, and nothing was written.</summary>
    AlreadyRegistered,

    /// <summary>The folder does not hold the program that opens the file type, so nothing was written.</summary>
    ProgramMissing,

    /// <summary>The operating system refused the registration; the outcome names the reason.</summary>
    Failed
}
