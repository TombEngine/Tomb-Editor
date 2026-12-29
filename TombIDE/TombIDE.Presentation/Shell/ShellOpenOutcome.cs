using TombIDE.Core.Sessions;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// How opening a project through the shell ended.
/// </summary>
public enum ShellOpenStatus
{
	/// <summary>The project is open in a new session, and the session is in front.</summary>
	Opened,

	/// <summary>The project was open already; its session is in front now.</summary>
	AlreadyOpen,

	/// <summary>The file is not a <c>.trproj</c> file (TombIDE can only open <c>.trproj</c> files).</summary>
	InvalidFileType,

	/// <summary>The project file is not there; <see cref="ShellOpenOutcome.Result"/> says where the nearest folder is that exists.</summary>
	FileMissing,

	/// <summary>The project file cannot be read.</summary>
	Unreadable,

	/// <summary>Another process has the project open.</summary>
	LockedByAnotherProcess,

	/// <summary>The folder that the user picked for a missing project has no project file that can be told from the others.</summary>
	NotFoundInFolder,

	/// <summary>The project is open in this process without a window of its own (the rename of a project that is only on the list); it can be opened when that is done.</summary>
	Busy,

	/// <summary>The IDE is ending (<see cref="ShellViewModel.IsEnding"/>), so no project opens any more.</summary>
	Ending
}

/// <summary>
/// What opening a project through the shell gave.
/// </summary>
/// <param name="Status">How opening ended.</param>
/// <param name="Session">The session that is in front now, for <see cref="ShellOpenStatus.Opened"/> and <see cref="ShellOpenStatus.AlreadyOpen"/>.</param>
/// <param name="Result">What Core said, for the statuses that Core decided; <see langword="null"/> for the others.</param>
public sealed record ShellOpenOutcome(ShellOpenStatus Status, ProjectSessionViewModel? Session, SessionOpenResult? Result)
{
	/// <summary>Gets a value indicating whether a session is open for the project now.</summary>
	public bool IsOpen => Status is ShellOpenStatus.Opened or ShellOpenStatus.AlreadyOpen;
}
