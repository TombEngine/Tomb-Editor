namespace TombIDE.Extensions;

/// <summary>
/// A level in the list of a project, as it was when the extension asked for it.
/// </summary>
public sealed record ProjectLevel
{
	/// <summary>Gets the name that the user gave the level.</summary>
	public required string Name { get; init; }

	/// <summary>Gets the full path of the folder of the level. It can be outside of <see cref="GameProject.LevelsFolder"/>.</summary>
	public required string Folder { get; init; }

	/// <summary>
	/// Gets the full path of the <c>.prj2</c> file that TombIDE opens and builds: the one that the user chose, or the one that was saved last. It is <see langword="null"/> when there is none.
	/// </summary>
	public string? FileName { get; init; }

	/// <summary>Gets a value indicating whether the folder is missing, such as after the user moved it.</summary>
	public bool IsMissing { get; init; }
}
