using System;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// Names a project while it is open. A project that was renamed keeps its id, and one that is closed and opened again has another. To remember a project for longer, keep <see cref="GameProject.FileName"/>.
/// </summary>
/// <param name="Value">The value, which says nothing else.</param>
public readonly record struct ProjectId(Guid Value);

/// <summary>
/// An open project as it was when the extension asked for it. It does not follow later changes. A folder that it names can be missing.
/// </summary>
public sealed record GameProject
{
	/// <summary>Gets the id.</summary>
	public required ProjectId Id { get; init; }

	/// <summary>Gets the full path of the <c>.trproj</c> file.</summary>
	public required string FileName { get; init; }

	/// <summary>Gets the name that the user gave the project.</summary>
	public required string Name { get; init; }

	/// <summary>
	/// Gets the engine: <c>ten</c>, <c>trle</c>, <c>trng</c>, <c>trngce</c>, <c>tr1x</c>, <c>tr2x</c>, <c>tr3x</c>, <c>tr2main</c> or <c>tomb3</c>. A later version of TombIDE can have more of them.
	/// </summary>
	public required string EngineId { get; init; }

	/// <summary>
	/// Gets the name of the engine that the levels of the project are for, as levels and wads give it (<see cref="EngineInfo.Name"/>). Several engines of projects can have the same one.
	/// </summary>
	public required string Engine { get; init; }

	/// <summary>Gets the full path of the folder of the project.</summary>
	public required string Folder { get; init; }

	/// <summary>Gets the full path of the folder that has the files of the engine.</summary>
	public required string EngineFolder { get; init; }

	/// <summary>Gets the full path of the folder of the levels. A level can also be somewhere else.</summary>
	public required string LevelsFolder { get; init; }

	/// <summary>Gets the full path of the folder of the scripts.</summary>
	public required string ScriptFolder { get; init; }
}
