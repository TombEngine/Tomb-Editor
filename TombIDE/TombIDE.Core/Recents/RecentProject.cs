using System;
using System.IO;

namespace TombIDE.Core.Recents;

/// <summary>
/// An entry of the list of projects.
/// </summary>
/// <param name="ProjectFile">The full path of the project file.</param>
/// <param name="LastOpenedUtc">When the project was last opened, or <see langword="null"/> when the list holds no time for it.</param>
public sealed record RecentProject(string ProjectFile, DateTime? LastOpenedUtc)
{
	/// <summary>The folder of the project file, which is what tells one project from another.</summary>
	public string Folder => Path.GetDirectoryName(ProjectFile) ?? string.Empty;

	/// <summary>
	/// Tells whether the project file is not there now. The entry stays on the list all the same: the drive may be away for a moment.
	/// </summary>
	/// <returns><see langword="true"/> when the file does not exist.</returns>
	public bool IsMissing()
		=> !File.Exists(ProjectFile);
}

/// <summary>
/// What adding a project to the list did.
/// </summary>
/// <param name="Added">Whether the project was added; <see langword="false"/> when a project of the same folder was on the list already.</param>
/// <param name="Entry">The entry that stands for the project: the new one, or the one that was there.</param>
public sealed record RecentAddResult(bool Added, RecentProject Entry);
