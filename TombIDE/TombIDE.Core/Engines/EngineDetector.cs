using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombIDE.Core.Engines;

/// <summary>
/// Finds out which engine a project folder or an engine executable belongs to. It only reads: it never writes to the folder and never throws for a folder that has
/// no engine.
/// </summary>
public sealed class EngineDetector
{
	private readonly IEngineCatalog _catalog;

	/// <summary>
	/// Creates a detector.
	/// </summary>
	/// <param name="catalog">The engines to detect.</param>
	public EngineDetector(IEngineCatalog catalog)
		=> _catalog = catalog;

	/// <summary>
	/// Finds the engine of a project folder. The executable is searched in the <c>Engine</c> folder, in the platform folder of the <c>Engine</c> folder, in the platform
	/// folder of the project folder and in the project folder itself, in that order.
	/// </summary>
	/// <param name="projectFolder">The project folder.</param>
	/// <returns>The detection; <see cref="DetectionOutcome.NotFound"/> for a folder that is empty, does not exist or has no engine executable.</returns>
	public EngineDetection DetectFromFolder(string projectFolder)
	{
		string? executable = FindExecutable(projectFolder);

		return executable is null ? EngineDetection.NotFound() : DetectFromExecutable(executable);
	}

	/// <summary>
	/// Finds the engine of an executable from its name and the files next to it.
	/// </summary>
	/// <param name="executablePath">The path of the executable.</param>
	/// <returns>The detection; <see cref="DetectionOutcome.NotFound"/> when no engine has an executable of that name.</returns>
	public EngineDetection DetectFromExecutable(string executablePath)
	{
		IReadOnlyList<EngineDefinition> candidates = _catalog.WithExecutable(Path.GetFileName(executablePath));

		if (candidates.Count == 0)
			return EngineDetection.NotFound(executablePath);

		string folder = Path.GetDirectoryName(executablePath) ?? string.Empty;

		candidates = NarrowByCompanionFile(candidates, folder);

		if (candidates.Count > 1 && candidates.All(static candidate => candidate.Trx is not null))
			candidates = TrxGameIdentifier.Narrow(candidates, folder);

		return candidates.Count == 1
			? new(DetectionOutcome.Detected, candidates[0].Id, [], executablePath)
			: new(DetectionOutcome.Ambiguous, null, [.. candidates.Select(static candidate => candidate.Id)], executablePath);
	}

	// Two engines can share an executable name. The one with a companion file is installed when the file is there, and the one without when it is not. Of two engines
	// whose companion files are both there, the one that extends the other is installed.
	private static IReadOnlyList<EngineDefinition> NarrowByCompanionFile(IReadOnlyList<EngineDefinition> candidates, string folder)
	{
		if (candidates.Count < 2)
			return candidates;

		EngineDefinition[] withCompanion = [.. candidates.Where(candidate => candidate.Executables.CompanionFile is { } file && File.Exists(Path.Combine(folder, file)))];

		if (withCompanion.Length == 0)
			return [.. candidates.Where(static candidate => candidate.Executables.CompanionFile is null)];

		return [.. withCompanion.Where(candidate => !withCompanion.Any(other => string.Equals(other.Executables.Extends, candidate.Id, StringComparison.Ordinal)))];
	}

	private string? FindExecutable(string projectFolder)
	{
		string engineFolder = Path.Combine(projectFolder, ProjectFolderNames.Engine);
		string[] platformFolders = [.. _catalog.Engines.Select(static engine => engine.Executables.Platform).OfType<PlatformFolders>().Select(static platform => Environment.Is64BitOperatingSystem ? platform.X64 : platform.X86).Distinct()];

		IEnumerable<string> folders =
		[
			engineFolder,
			.. platformFolders.Select(platformFolder => Path.GetFullPath(Path.Combine(engineFolder, platformFolder))),
			.. platformFolders.Select(platformFolder => Path.GetFullPath(Path.Combine(projectFolder, platformFolder))),
			projectFolder
		];

		foreach (string folder in folders.Where(Directory.Exists))
		{
			string? executable = FindExecutableIn(folder);

			if (executable is not null)
				return executable;
		}

		return null;
	}

	// The first executable that has the name of an engine, with the engines and their names in priority order.
	private string? FindExecutableIn(string folder)
	{
		string[] files = FolderReader.GetFiles(folder, "*.exe");

		foreach (string name in _catalog.Engines.SelectMany(static engine => engine.Executables.Names))
		{
			string? file = files.FirstOrDefault(candidate => string.Equals(Path.GetFileName(candidate), name, StringComparison.OrdinalIgnoreCase));

			if (file is not null)
				return file;
		}

		return null;
	}
}
