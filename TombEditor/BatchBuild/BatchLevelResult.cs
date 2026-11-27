#nullable enable

namespace TombEditor.BatchBuild;

/// <summary>What happened to one entry of the batch list.</summary>
public enum BatchLevelStatus
{
    /// <summary>The level was built.</summary>
    Succeeded,

    /// <summary>The level was not built. <see cref="BatchLevelResult.Failure"/> says why.</summary>
    Failed,

    /// <summary>The entry was left alone (it is not a <c>.prj2</c> file). A skipped entry is not a failure.</summary>
    Skipped,

    /// <summary>The run was canceled while the level was being built.</summary>
    Canceled
}

/// <summary>Why a level was not built or not tried.</summary>
public enum BatchFailure
{
    /// <summary>No failure.</summary>
    None,

    /// <summary>The entry does not end in <c>.prj2</c>.</summary>
    NotPrj2,

    /// <summary>The file is not there.</summary>
    FileMissing,

    /// <summary>The file could not be read as a level project.</summary>
    OpenFailed,

    /// <summary>The project is of a format that this Tomb Editor cannot build (the sound system of a very old version).</summary>
    UnsupportedProject,

    /// <summary>The level project has no wad (object file). A level cannot be compiled without one.</summary>
    NoWad,

    /// <summary>A wad of the level project could not be loaded.</summary>
    WadMissing,

    /// <summary>A texture of the level project could not be loaded.</summary>
    TextureMissing,

    /// <summary>The path or file name of the compiled level is not usable (it has no extension).</summary>
    InvalidOutput,

    /// <summary>The compiler stopped with an error.</summary>
    CompileFailed,

    /// <summary>An exception that the level builder did not handle.</summary>
    Unexpected,

    /// <summary>The run was canceled.</summary>
    Canceled
}

/// <summary>
/// The outcome of one entry of the batch list.
/// </summary>
/// <param name="Status">What happened.</param>
/// <param name="Failure">Why the level was not built, or <see cref="BatchFailure.None"/>.</param>
/// <param name="OutputPath">The compiled level of a level that was built; otherwise <see langword="null"/>.</param>
/// <param name="Message">A sentence for the user, or <see langword="null"/>.</param>
public sealed record BatchLevelResult(BatchLevelStatus Status, BatchFailure Failure, string? OutputPath, string? Message)
{
    /// <summary>Makes the result of a level that was built.</summary>
    public static BatchLevelResult Succeeded(string outputPath)
        => new(BatchLevelStatus.Succeeded, BatchFailure.None, outputPath, null);

    /// <summary>Makes the result of a level that was not built.</summary>
    public static BatchLevelResult Failed(BatchFailure failure, string message)
        => new(BatchLevelStatus.Failed, failure, null, message);

    /// <summary>Makes the result of an entry that was left alone.</summary>
    public static BatchLevelResult Skipped(BatchFailure failure, string message)
        => new(BatchLevelStatus.Skipped, failure, null, message);

    /// <summary>Makes the result of a level whose build was canceled.</summary>
    public static BatchLevelResult Canceled()
        => new(BatchLevelStatus.Canceled, BatchFailure.Canceled, null, "The build was canceled.");
}
