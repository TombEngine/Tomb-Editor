namespace TombIDE.Core.Build;

/// <summary>
/// The exit codes of Tomb Editor in batch mode. They are the numbers of <c>TombEditor.BatchBuild.BatchExitCode</c>; a test of the editor compares the two lists.
/// </summary>
public static class BatchExitCodes
{
	/// <summary>Every level that is a <c>.prj2</c> file was built.</summary>
	public const int Success = 0;

	/// <summary>Something that was not expected stopped the run.</summary>
	public const int UnexpectedError = 1;

	/// <summary>The batch list is missing, unreadable, or has no <c>.prj2</c> file.</summary>
	public const int InvalidArguments = 2;

	/// <summary>The run finished and at least one level was not built.</summary>
	public const int BuildFailed = 3;

	/// <summary>The run was canceled.</summary>
	public const int Canceled = 4;

	/// <summary>Tomb Editor could not start (its catalogs are missing or broken).</summary>
	public const int StartupFailed = 5;
}
