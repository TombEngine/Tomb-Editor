using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;

namespace TombLib.Scripting.Profiles;

/// <summary>
/// The one place that turns the <see cref="LanguageBinding.RootFolder"/> of a binding into a normalized relative root and
/// a full path.
/// </summary>
/// <remarks>
/// A binding root is relative to the script folder and stays below it: a rooted path or a <c>..</c> segment would let a
/// profile (or a project override file) point a language at files outside the script folder. The workspace, the profile
/// matcher and <see cref="BindingKey"/> all use this helper, so they agree on which folder a binding is rooted at.
/// </remarks>
public static class BindingRoot
{
	private static readonly char[] s_separators = ['/', '\\'];

	/// <summary>
	/// Normalizes a binding root to a relative path written with slashes: no leading, trailing or repeated separators and
	/// no <c>.</c> segments, so <c>.</c>, <c>./</c> and an empty text all become the empty string (the script folder itself).
	/// </summary>
	/// <param name="rootFolder">The root folder of a binding, relative to the script folder.</param>
	/// <returns>The normalized relative root.</returns>
	/// <exception cref="ArgumentException"><paramref name="rootFolder"/> is rooted or has a <c>..</c> segment.</exception>
	public static string Normalize(string rootFolder)
	{
		if (Path.IsPathRooted(rootFolder) || rootFolder.StartsWith('/') || rootFolder.StartsWith('\\'))
			throw new ArgumentException("The binding root must be relative to the script folder.", nameof(rootFolder));

		List<string> segments = [];

		foreach (string segment in rootFolder.Split(s_separators, StringSplitOptions.RemoveEmptyEntries))
		{
			if (segment == "..")
				throw new ArgumentException("The binding root must stay below the script folder.", nameof(rootFolder));

			if (segment != ".")
				segments.Add(segment);
		}

		return string.Join('/', segments);
	}

	/// <summary>
	/// Gets the full path of the folder a binding is rooted at.
	/// </summary>
	/// <param name="scriptFolder">The absolute path of the script folder.</param>
	/// <param name="rootFolder">The root folder of the binding, relative to the script folder.</param>
	/// <returns>The normalized full path of the script folder combined with the binding root.</returns>
	/// <exception cref="ArgumentException">
	/// <paramref name="rootFolder"/> is rooted or has a <c>..</c> segment, or <paramref name="scriptFolder"/> is not a fully qualified path.
	/// </exception>
	public static string GetFullPath(string scriptFolder, string rootFolder)
		=> LocalPath.Normalize(Path.Combine(scriptFolder, Normalize(rootFolder)));
}
