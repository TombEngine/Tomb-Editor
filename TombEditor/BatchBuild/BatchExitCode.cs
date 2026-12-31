#nullable enable

namespace TombEditor.BatchBuild;

/// <summary>
/// The exit codes of Tomb Editor in batch mode (a command line whose first argument is a batch list <c>.xml</c> file). The same code is the last field of the
/// <c>END</c> line that the process writes to its standard output (see <see cref="BatchReport"/>).
/// </summary>
public enum BatchExitCode
{
    /// <summary>Every level of the list that is a <c>.prj2</c> file was built.</summary>
    Success = 0,

    /// <summary>Something that was not expected stopped the run (an exception outside of a level, or an exception that the level builder did not handle).</summary>
    UnexpectedError = 1,

    /// <summary>The command line or the batch list is not usable: the file is missing or is not a batch list, or the list has no <c>.prj2</c> file.</summary>
    InvalidArguments = 2,

    /// <summary>The run finished and at least one level was not built. The other levels of the list were built anyway.</summary>
    BuildFailed = 3,

    /// <summary>The run was canceled before it finished.</summary>
    Canceled = 4,

    /// <summary>Tomb Editor could not start: the catalogs it needs are missing or broken.</summary>
    StartupFailed = 5
}
