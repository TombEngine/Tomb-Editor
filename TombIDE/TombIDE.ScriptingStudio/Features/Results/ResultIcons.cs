using Nickelony.Toolkit.TreeList;
using System;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Icons;
using TombLib.Icons;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// The icons of the rows of a result tree: the kind of a symbol, or the file icon of the Explorer for a row that stands for a file.
/// </summary>
internal static class ResultIcons
{
	private const string FilePrefix = "file:";

	/// <summary>
	/// Gets the icon key of a row that stands for a file.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns>The key.</returns>
	public static string ForFile(string path)
		=> FilePrefix + path;

	/// <summary>
	/// Gets the icon of a row.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <returns>The image, or <see langword="null"/> for a row with no icon.</returns>
	public static object? Create(TreeListRow row)
	{
		if (row.Descriptor.IconKey is not { } key)
			return null;

		return key.StartsWith(FilePrefix, StringComparison.Ordinal)
			? IconSources.Load(ExplorerIcons.Pick("file", key[FilePrefix.Length..]))
			: StudioIcons.Resolve(key);
	}
}
