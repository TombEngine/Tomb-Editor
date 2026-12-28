namespace TombIDE.Extensions;

/// <summary>
/// Tells about the projects that are open in TombIDE. It can be used on any thread.
/// </summary>
/// <remarks>
/// A project that TombIDE opens with its start can come shortly after <see cref="TombLib.Extensions.IProgram.Ready"/>. An extension changes a project only through
/// the commands of the program (<see cref="TombLib.Extensions.IProgramCommands"/>), which TombIDE cannot undo; what it changes in the files of the project is its own affair.
/// </remarks>
public interface IOpenProjects
{
	/// <summary>Gets the project that is in front, or <see langword="null"/> while the start page is. Ask each time, because the user can go to another project.</summary>
	GameProject? Front { get; }
}
