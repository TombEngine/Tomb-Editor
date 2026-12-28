namespace TombIDE.Extensions;

/// <summary>
/// Tells about the project that is in front in TombIDE. It can be used on any thread.
/// </summary>
/// <remarks>
/// A project that TombIDE opens with its start can come shortly after <see cref="TombLib.Extensions.IProgram.Ready"/>. An extension changes the project only through
/// the commands of the program (<see cref="TombLib.Extensions.IProgramCommands"/>), which TombIDE cannot undo; what it changes in the files of the project is its own affair.
/// </remarks>
public interface IOpenProject
{
	/// <summary>Gets the full path of the <c>.trproj</c> file, or <see langword="null"/> while the start page is in front.</summary>
	string? FileName { get; }
}
