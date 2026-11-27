using System;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// What a project name has to be. The name is kept as the user typed it (only trimmed); the project file and, when the user wants it, the project folder are named after a
/// sanitized form of it (<see cref="ProjectFileNames.Sanitize"/>).
/// </summary>
public static class ProjectNameRules
{
	/// <summary>
	/// Checks a project name.
	/// </summary>
	/// <param name="name">The name that the user typed.</param>
	/// <returns>The name without the blanks at its ends.</returns>
	/// <exception cref="ProjectSetupException">The name is empty, or is <c>Engine</c> (whatever its case), which is the name of the folder inside a project.</exception>
	public static string Require(string? name)
	{
		string trimmed = name?.Trim() ?? string.Empty;

		if (trimmed.Length == 0)
			throw new ProjectSetupException(ProjectSetupProblem.InvalidName, null, "The project name is empty.");

		if (IsReserved(trimmed))
			throw new ProjectSetupException(ProjectSetupProblem.ReservedName, trimmed, "The project name '" + trimmed + "' is the name of the folder inside a project.");

		return trimmed;
	}

	/// <summary>
	/// Tells whether a name is the name of the folder inside a project, as it is or after the sanitizing that a file name gets.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns><see langword="true"/> for <c>Engine</c> in any case.</returns>
	public static bool IsReserved(string name)
		=> string.Equals(name.Trim(), ProjectFolderNames.Engine, StringComparison.OrdinalIgnoreCase)
			|| string.Equals(ProjectFileNames.Sanitize(name), ProjectFolderNames.Engine, StringComparison.OrdinalIgnoreCase);
}
