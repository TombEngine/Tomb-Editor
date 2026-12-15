using System;
using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Engines;

/// <summary>
/// How an engine of a project is updated from a newer package: what is replaced, what is kept, and from which version on it can be done.
/// </summary>
/// <param name="MinimumAutoUpdateVersion">The oldest installed version that can be updated automatically.</param>
/// <param name="BelowMinimumReason">Why an older version cannot be updated.</param>
/// <param name="Paths">What the update replaces. The paths are looked for in the package of the engine.</param>
public sealed record UpdateRules(Version MinimumAutoUpdateVersion, UpdateBlockReason BelowMinimumReason, IReadOnlyList<UpdatePath> Paths)
{
	/// <summary>
	/// Archives of the IDE (relative to the templates folder, like <see cref="InstallLayout.Layers"/>) that are extracted whole after the package, and replace the files that they
	/// have in common with the project. The files of the engine that are not part of its package (the external libraries) come this way.
	/// </summary>
	public IReadOnlyList<string> ReplacingLayers { get; init; } = [];

	/// <summary>
	/// Archives of the IDE (relative to the templates folder) whose files are added when the project does not have them yet and never replace a file: the resources that a release added
	/// and that the user may have changed.
	/// </summary>
	public IReadOnlyList<string> MissingResourceLayers { get; init; } = [];

	/// <summary>Whether the resources of the IDE are added when the project does not have them yet (see <see cref="MissingResourceLayers"/>).</summary>
	public bool AddsMissingResources => MissingResourceLayers.Count > 0;

	/// <summary>
	/// Whether an installed version can be updated automatically.
	/// </summary>
	/// <param name="installed">The installed version.</param>
	/// <returns><see langword="true"/> when <paramref name="installed"/> is at least <see cref="MinimumAutoUpdateVersion"/>.</returns>
	public bool CanUpdateFrom(Version installed)
		=> installed >= MinimumAutoUpdateVersion;

	/// <summary>
	/// The paths that an update from one version to another replaces, as they are listed in the confirmation: a path with a version gate is listed only when the update
	/// crosses that version.
	/// </summary>
	/// <param name="installed">The installed version.</param>
	/// <param name="latest">The version of the package.</param>
	/// <returns>The listed paths, relative to the project folder.</returns>
	public IReadOnlyList<string> ListReplacedPaths(Version installed, Version latest)
		=> [.. Paths.Where(path => path.AppliesTo(installed, latest)).Select(static path => path.Listed)];
}

/// <summary>
/// A folder or file that an update replaces.
/// </summary>
/// <param name="Pattern">The path or pattern in the engine folder: a folder or a file (<c>cfg/shaders</c>, <c>Scripts/SystemStrings.lua</c>) or every file of an extension (<c>*.exe</c>).</param>
/// <param name="Listed">How the path is listed in the confirmation, relative to the project folder.</param>
/// <param name="DeleteFirst">A path in the engine folder that is deleted before the new files are extracted, or <see langword="null"/>.</param>
/// <param name="WhenCrossing">A version: the path is replaced only when the update crosses it, or <see langword="null"/> when it is always replaced.</param>
public sealed record UpdatePath(string Pattern, string Listed, string? DeleteFirst = null, Version? WhenCrossing = null)
{
	/// <summary>
	/// Whether an update from <paramref name="installed"/> to <paramref name="latest"/> replaces the path.
	/// </summary>
	public bool AppliesTo(Version installed, Version latest)
		=> WhenCrossing is null || (latest >= WhenCrossing && installed < WhenCrossing);

	/// <summary>
	/// Whether an entry of the package belongs to the path. The entries of a package start with the engine folder (<c>Engine/</c>), and the pattern is looked for below it. A pattern of the
	/// form <c>*.ext</c> matches every file of the extension; any other pattern matches the file or the folder of that name and everything below the folder. A folder entry matches
	/// when it is the folder or below it.
	/// </summary>
	/// <param name="entryPath">The full name of the entry in the package, with <c>/</c> as the separator.</param>
	/// <returns><see langword="true"/> when the update replaces the entry.</returns>
	public bool Matches(string entryPath)
	{
		const string engineFolder = "Engine/";

		if (!entryPath.StartsWith(engineFolder, StringComparison.OrdinalIgnoreCase))
			return false;

		string relative = entryPath[engineFolder.Length..];

		if (Pattern.StartsWith("*.", StringComparison.Ordinal))
			return !relative.EndsWith('/') && relative.EndsWith(Pattern[1..], StringComparison.OrdinalIgnoreCase);

		string folder = Pattern.TrimEnd('/');

		return relative.Equals(folder, StringComparison.OrdinalIgnoreCase) || relative.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);
	}
}

/// <summary>
/// Why an installed version cannot be updated automatically.
/// </summary>
public enum UpdateBlockReason
{
	/// <summary>The installed version is too old to be updated.</summary>
	VersionTooOld,

	/// <summary>The release after the installed version changed the project layout and needs a manual migration.</summary>
	BreakingChanges
}
