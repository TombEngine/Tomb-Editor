using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombIDE.Core.Engines;

/// <summary>
/// Tells the games of the TRX engine apart. All of them run on the same executable (the executable of the three presets is the same file, byte for byte, and its
/// version resource has no game in it), so the only signals are the files of the project.
/// </summary>
/// <remarks>
/// The signals, from the most to the least reliable: the game folder of the gameflow file (<c>cfg/tr2/gameflow.json5</c>, which is what the current releases have), the
/// prefix of the gameflow file of an older release (<c>cfg/TR2X_gameflow.json5</c>), and the level data files, which only tell the first game (<c>.phd</c>) from the
/// others (<c>.tr2</c>). The second and the third game both have <c>.tr2</c> levels, so when no gameflow file names the game the result keeps both.
/// </remarks>
public static class TrxGameIdentifier
{
	/// <summary>
	/// Narrows the games that an executable can belong to.
	/// </summary>
	/// <param name="candidates">The engines that have the executable. Each has a <see cref="EngineDefinition.Trx"/> identity.</param>
	/// <param name="engineRoot">The engine folder of the project, next to the executable.</param>
	/// <returns>
	/// The games that the files allow: one when they decide, several when they do not, and <paramref name="candidates"/> as they are when the folder has no file
	/// that says anything.
	/// </returns>
	public static IReadOnlyList<EngineDefinition> Narrow(IReadOnlyList<EngineDefinition> candidates, string engineRoot)
	{
		EngineDefinition[] named = [.. candidates.Where(candidate => HasGameflowOfGame(candidate, engineRoot))];

		if (named.Length > 0)
			return named;

		return NarrowByLevelFiles(candidates, engineRoot);
	}

	private static bool HasGameflowOfGame(EngineDefinition candidate, string engineRoot)
	{
		if (candidate.Trx is not { } identity || candidate.Script.FixedFolder is not { } scriptFolder)
			return false;

		string scriptRoot = Path.Combine(engineRoot, scriptFolder);

		if (!Directory.Exists(scriptRoot))
			return false;

		string gameFolder = Path.Combine(scriptRoot, identity.GameFolder);

		if (Directory.Exists(gameFolder) && Directory.EnumerateFiles(gameFolder, "*gameflow.json5", SearchOption.TopDirectoryOnly).Any())
			return true;

		return Directory.EnumerateFiles(scriptRoot, "*gameflow.json5", SearchOption.TopDirectoryOnly)
			.Select(static file => Path.GetFileName(file))
			.Any(name => identity.GameflowPrefixes.Any(prefix => name.StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase)));
	}

	private static IReadOnlyList<EngineDefinition> NarrowByLevelFiles(IReadOnlyList<EngineDefinition> candidates, string engineRoot)
	{
		string dataFolder = Path.Combine(engineRoot, "data");

		if (!Directory.Exists(dataFolder))
			return candidates;

		// The extension with the most level files names the games that have it. Equal counts say nothing.
		var counts = candidates
			.Select(static candidate => candidate.DataFileExtension)
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToDictionary(static extension => extension, extension => Directory.GetFiles(dataFolder, "*" + extension, SearchOption.TopDirectoryOnly).Length, StringComparer.OrdinalIgnoreCase);

		int most = counts.Values.Max();

		if (most == 0 || counts.Values.Count(count => count == most) != 1)
			return candidates;

		string winner = counts.Single(pair => pair.Value == most).Key;

		return [.. candidates.Where(candidate => string.Equals(candidate.DataFileExtension, winner, StringComparison.OrdinalIgnoreCase))];
	}
}
