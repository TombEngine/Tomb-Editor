using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TombIDE.Extensions;

/// <summary>
/// More of an open project, as it was when the extension asked for it (<see cref="IOpenProjects.GetDetailsAsync"/>).
/// </summary>
[Experimental(ExperimentalTypes.Projects)]
public sealed record ProjectDetails
{
	/// <summary>Gets the name of the language that the project is written in, such as <c>English</c>.</summary>
	public required string DefaultLanguage { get; init; }

	/// <summary>Gets the names of all languages of the project.</summary>
	public required IReadOnlyList<string> Languages { get; init; }

	/// <summary>Gets the full path of the program that starts the game: the launcher of the project, or the engine when it has none. It is <see langword="null"/> when there is neither.</summary>
	public string? Launcher { get; init; }

	/// <summary>Gets the full path of the main script, or <see langword="null"/> when the script folder does not have it.</summary>
	public string? MainScript { get; init; }
}
