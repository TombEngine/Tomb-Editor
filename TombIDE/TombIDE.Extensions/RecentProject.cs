using System;

namespace TombIDE.Extensions;

/// <summary>
/// A project in the list of the start page.
/// </summary>
/// <param name="FileName">The full path of the <c>.trproj</c> file (<see cref="IOpenProjects.OpenAsync"/>).</param>
/// <param name="Name">The name of the project, or the name of the file when that cannot be read.</param>
public sealed record RecentProject(string FileName, string Name)
{
	/// <summary>Gets the engine (<see cref="GameProject.EngineId"/>), or <see langword="null"/> when the file cannot be read.</summary>
	public string? EngineId { get; init; }

	/// <summary>Gets when the project was opened last, or <see langword="null"/> when that is not known.</summary>
	public DateTimeOffset? LastOpened { get; init; }

	/// <summary>Gets a value indicating whether the file is missing, such as while its drive is not there.</summary>
	public bool IsMissing { get; init; }
}
