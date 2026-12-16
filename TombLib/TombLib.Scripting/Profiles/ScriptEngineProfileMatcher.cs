using Nickelony.Toolkit.FileEnumeration;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.State;

namespace TombLib.Scripting.Profiles;

/// <summary>
/// Answers which language binding owns a file, which builders a save triggers and whether a file is required,
/// for one engine profile and one script folder.
/// </summary>
/// <remarks>
/// A file belongs to the first binding, in profile order, whose include globs match and whose exclude globs do not.
/// There is no specificity ranking: a profile that needs precedence orders its bindings. Globs are matched with
/// <see cref="PathGlobFilter"/> against the path below the binding root, written with slashes. A file outside the
/// binding root belongs to no binding, and neither does a file inside the project state folder. The matcher is
/// immutable, so any thread can use it.
/// </remarks>
public sealed class ScriptEngineProfileMatcher
{
	private readonly string _scriptFolder;
	private readonly LocalPathComparisonPolicy _comparison;
	private readonly BindingFilters[] _bindings;
	private readonly TriggerFilter[] _triggers;
	private readonly string[] _requiredFiles;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptEngineProfileMatcher"/> class.
	/// </summary>
	/// <param name="profile">The engine profile whose bindings, builders and required files are matched.</param>
	/// <param name="scriptFolder">The absolute path of the script folder, which the binding roots are relative to.</param>
	/// <param name="comparison">The path comparison policy; defaults to the policy of the current platform.</param>
	/// <exception cref="ArgumentException">
	/// <paramref name="scriptFolder"/> is not a fully qualified path, or the root folder of a binding is rooted or has a <c>..</c> segment.
	/// </exception>
	public ScriptEngineProfileMatcher(ScriptEngineProfile profile, string scriptFolder, LocalPathComparisonPolicy? comparison = null)
	{
		_comparison = comparison ?? LocalPathComparisonPolicy.ForCurrentPlatform;
		_scriptFolder = LocalPath.Normalize(scriptFolder);

		_bindings = [.. profile.Languages.Select(CreateBindingFilters)];
		_triggers = [.. profile.Builders.Select(builder => new TriggerFilter(builder, new PathGlobFilter(builder.Triggers, _comparison)))];
		_requiredFiles = [.. profile.RequiredFiles.Select(file => file.Replace('\\', '/').Trim('/'))];
	}

	/// <summary>
	/// Finds the language binding that owns a file.
	/// </summary>
	/// <param name="filePath">The absolute path of the file.</param>
	/// <returns>The owning binding, or <see langword="null"/> when no binding owns the file and it opens as plain text.</returns>
	public LanguageBinding? FindBinding(string filePath)
	{
		if (!LocalPath.TryNormalize(filePath, out string normalizedPath))
			return null;

		foreach (BindingFilters filters in _bindings)
		{
			if (!LocalPath.TryGetRelativePathWithSlashes(normalizedPath, filters.Root, _comparison, out string relativePath))
				continue;

			if (relativePath.Length == 0 || ProjectStateFolder.IsExcludedRelativePath(relativePath))
				continue;

			if (filters.Include.Matches(relativePath) && !filters.Exclude.MatchesPathOrAncestor(relativePath))
				return filters.Binding;
		}

		return null;
	}

	/// <summary>
	/// Determines whether the profile leaves a folder out in full, as the <c>Engine</c> folder of a TombEngine script folder: the folder lies below the root of at least one binding,
	/// and every binding that has it below its root excludes it by an exclude glob. The file explorer does not list such a folder and the new file is not made in it.
	/// </summary>
	/// <param name="folderPath">The absolute path of the folder.</param>
	/// <returns><see langword="true"/> when no binding can own a file in the folder; otherwise, <see langword="false"/>.</returns>
	public bool IsFolderExcluded(string folderPath)
	{
		if (!LocalPath.TryNormalize(folderPath, out string normalizedPath))
			return false;

		bool isBelowARoot = false;

		foreach (BindingFilters filters in _bindings)
		{
			if (!LocalPath.TryGetRelativePathWithSlashes(normalizedPath, filters.Root, _comparison, out string relativePath) || relativePath.Length == 0)
				continue;

			if (!filters.Exclude.MatchesPathOrAncestor(relativePath))
				return false;

			isBelowARoot = true;
		}

		return isBelowARoot;
	}

	/// <summary>
	/// Finds the builders that saving a file triggers when building on save.
	/// </summary>
	/// <param name="filePath">The absolute path of the saved file.</param>
	/// <returns>The triggered builders, in profile order.</returns>
	public IReadOnlyList<BuilderBinding> FindTriggeredBuilders(string filePath)
	{
		if (!TryGetScriptRelativePath(filePath, out string relativePath))
			return [];

		return [.. _triggers.Where(trigger => trigger.Filter.Matches(relativePath)).Select(trigger => trigger.Builder)];
	}

	/// <summary>
	/// Determines whether the engine requires a file, so renaming or deleting it needs a confirmation.
	/// </summary>
	/// <param name="filePath">The absolute path of the file.</param>
	/// <returns><see langword="true"/> when the file is one of the profile's required files; otherwise, <see langword="false"/>.</returns>
	public bool IsRequiredFile(string filePath)
		=> TryGetScriptRelativePath(filePath, out string relativePath) && _requiredFiles.Contains(relativePath, _comparison.Comparer);

	private BindingFilters CreateBindingFilters(LanguageBinding binding)
	{
		string root = BindingRoot.GetFullPath(_scriptFolder, binding.RootFolder);

		return new(binding, root, new PathGlobFilter(binding.Include, _comparison), new PathGlobFilter(binding.Exclude, _comparison));
	}

	private bool TryGetScriptRelativePath(string filePath, out string relativePath)
	{
		relativePath = string.Empty;

		return LocalPath.TryNormalize(filePath, out string normalizedPath)
			&& LocalPath.TryGetRelativePathWithSlashes(normalizedPath, _scriptFolder, _comparison, out relativePath)
			&& relativePath.Length > 0;
	}

	private sealed record BindingFilters(LanguageBinding Binding, string Root, PathGlobFilter Include, PathGlobFilter Exclude);

	private sealed record TriggerFilter(BuilderBinding Builder, PathGlobFilter Filter);
}
