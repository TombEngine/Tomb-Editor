using Nickelony.Toolkit.FileSearch;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Features.FindInFiles;

/// <summary>
/// The files that a search of a scope found, and what the search could not say about the others.
/// </summary>
/// <param name="Files">The files with their matches, sorted by path.</param>
/// <param name="Truncated">Whether the search stopped at its limit, so files may be missing.</param>
/// <param name="FilesTimedOut">How many files the search left out because their match attempt timed out.</param>
internal readonly record struct ScopeSearchResult(List<FileSearchFileMatch> Files, bool Truncated, int FilesTimedOut);
