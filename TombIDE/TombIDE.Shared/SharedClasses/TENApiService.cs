#nullable enable

using LuaApiBuilder;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TombIDE.Shared.NewStructure;
using TombLib.LevelData;

namespace TombIDE.Shared.SharedClasses;

public static class TENApiService
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// The name of the folder of the API stubs, in the script root directory.
	/// </summary>
	public const string ApiFolderName = ".API";

	/// <summary>
	/// The name of the Lua language server configuration, in the script root directory.
	/// </summary>
	public const string LuarcFileName = ".luarc.json";

	/// <summary>
	/// The name of the stamp file inside the <c>.API</c> folder that TombIDE generates. It records the engine version and the manifest: the files that the generation wrote. It is written
	/// first, and the main file of the stubs (<see cref="MainFileName"/>) last, so a folder with the stamp and without the main file is a partial one of ours and is generated again.
	/// The manifest is what makes a file ours: a file of the folder that the manifest does not list was added by the author and is never replaced or deleted.
	/// </summary>
	public const string StampFileName = ".tide-api.json";

	/// <summary>
	/// The name of the main file of the stubs, which the converter writes last.
	/// </summary>
	public const string MainFileName = "TEN.lua";

	/// <summary>
	/// The prefix of the temporary folders that the stubs are generated into before they replace the <c>.API</c> folder.
	/// </summary>
	public const string TemporaryFolderPrefix = ".API.tmp-";

	/// <summary>
	/// The prefix of the folder that the old <c>.API</c> is renamed to while the new one is swapped in. It is deleted when it holds only files of the manifest, and stays, with the
	/// files of the author in it, when one of them could not be moved into the new folder.
	/// </summary>
	public const string ReplacedFolderPrefix = ".API.old-";

	/// <summary>
	/// Injects the TEN API into the specified game project's script root directory: the stubs are generated again and the
	/// <c>.luarc.json</c> of TombIDE replaces the one of the project. The engine install and update use this.
	/// </summary>
	public static void InjectTENApi(IGameProject project, Version currentEngineVersion)
	{
		if (project.GameVersion != TRVersion.Game.TombEngine)
			return;

		GenerateApi(project, currentEngineVersion);
		_ = CopyLuarc(project, overwrite: true);
	}

	/// <summary>
	/// Generates the API stubs of the engine version into the <c>.API</c> folder of the script root directory of a Tomb Engine project.
	/// </summary>
	/// <remarks>
	/// The stubs are generated into a temporary folder beside <c>.API</c> and the folder is swapped in when they are complete, so a failure (a full disk, a locked file) never leaves a
	/// partial <c>.API</c> behind. The stamp file records the engine version, or none when the engine files are missing (version 0.0), so a later open can generate the stubs again, and the
	/// manifest of the files that were generated. A file in an existing <c>.API</c> that the old manifest does not list was added by the author: it is moved into the new folder, and
	/// when it cannot be moved the old folder is renamed and kept, with a warning, never deleted.
	/// </remarks>
	/// <param name="project">The project.</param>
	/// <param name="currentEngineVersion">The engine version the stubs describe.</param>
	/// <param name="sourceDirectory">The folder with <c>API.xml</c>, or <see langword="null"/> for the TEN folder of TombIDE.</param>
	public static void GenerateApi(IGameProject project, Version currentEngineVersion, string? sourceDirectory = null)
	{
		if (project.GameVersion != TRVersion.Game.TombEngine)
			return;

		string inputPath = Path.Combine(sourceDirectory ?? DefaultPaths.TENApiDirectory, "API.xml");
		string scriptRoot = project.GetScriptRootDirectory();
		string outputPath = Path.Combine(scriptRoot, ApiFolderName);
		string temporaryPath = Path.Combine(scriptRoot, TemporaryFolderPrefix + Guid.NewGuid().ToString("N"));

		try
		{
			_ = Directory.CreateDirectory(temporaryPath);
			WriteStamp(temporaryPath, currentEngineVersion);

			new ApiConverter().Convert(currentEngineVersion, inputPath, temporaryPath);

			// The manifest is what the converter wrote; the stamp is written again with it.
			List<string> manifest = ListFiles(temporaryPath);

			WriteStamp(temporaryPath, currentEngineVersion, manifest);
			SwapIn(temporaryPath, outputPath, manifest);
		}
		catch
		{
			TryDelete(temporaryPath);

			throw;
		}
	}

	/// <summary>
	/// Tells whether an engine version is known: the version of a project whose engine files are missing is 0.0.
	/// </summary>
	/// <param name="version">The version.</param>
	/// <returns><see langword="true"/> for a real version.</returns>
	public static bool IsKnownVersion(Version version)
		=> version.Major > 0 || version.Minor > 0;

	/// <summary>
	/// Reads the stamp that TombIDE wrote into a <c>.API</c> folder.
	/// </summary>
	/// <param name="apiFolder">The <c>.API</c> folder.</param>
	/// <param name="engineVersion">The engine version of the stubs, or <see langword="null"/> when the stamp records none.</param>
	/// <returns><see langword="true"/> when the folder has a stamp of TombIDE (the stubs are ours), whatever it records.</returns>
	public static bool TryReadStamp(string apiFolder, out Version? engineVersion)
	{
		engineVersion = null;

		string path = Path.Combine(apiFolder, StampFileName);

		if (!File.Exists(path))
			return false;

		try
		{
			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));

			if (document.RootElement.TryGetProperty("engineVersion", out JsonElement value) && value.ValueKind == JsonValueKind.String && Version.TryParse(value.GetString(), out Version? parsed))
				engineVersion = parsed;
		}
		catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
		{
			// A stamp that cannot be read still says that the folder is ours; it records no version.
		}

		return true;
	}

	/// <summary>
	/// Reads the manifest that TombIDE wrote into the stamp of a <c>.API</c> folder: the files, relative to the folder with <c>/</c> as the separator, that the generation wrote.
	/// </summary>
	/// <param name="apiFolder">The <c>.API</c> folder.</param>
	/// <param name="files">The files of the manifest, or <see langword="null"/> when the folder has no stamp or the stamp lists no files (a folder of an earlier TombIDE).</param>
	/// <returns><see langword="true"/> when the folder has a manifest.</returns>
	public static bool TryReadManifest(string apiFolder, out HashSet<string>? files)
	{
		files = null;

		string path = Path.Combine(apiFolder, StampFileName);

		if (!File.Exists(path))
			return false;

		try
		{
			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));

			if (document.RootElement.TryGetProperty("files", out JsonElement list) && list.ValueKind == JsonValueKind.Array)
			{
				files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

				foreach (JsonElement item in list.EnumerateArray().Where(static item => item.ValueKind == JsonValueKind.String))
					_ = files.Add(item.GetString() ?? string.Empty);
			}
		}
		catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
		{
			// A stamp that cannot be read lists nothing.
			files = null;
		}

		return files is not null;
	}

	/// <summary>
	/// Deletes the temporary folders of generations that did not finish (the process ended in the middle), unless one is young enough to belong to a generation that is still running,
	/// and the renamed old <c>.API</c> folders that hold only files of their manifest (a swap that could not delete them because an editor held a file). A renamed folder that holds a file
	/// of the author stays.
	/// </summary>
	/// <param name="scriptRoot">The script root directory.</param>
	public static void DeleteStaleTemporaryFolders(string scriptRoot)
	{
		if (!Directory.Exists(scriptRoot))
			return;

		foreach (string folder in Directory.EnumerateDirectories(scriptRoot, TemporaryFolderPrefix + "*"))
		{
			if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(folder) > TimeSpan.FromHours(1))
				TryDelete(folder);
		}

		foreach (string folder in Directory.EnumerateDirectories(scriptRoot, ReplacedFolderPrefix + "*"))
		{
			if (HoldsOnlyManifestFiles(folder))
				TryDelete(folder);
		}
	}

	private static void WriteStamp(string folder, Version engineVersion, IReadOnlyList<string>? files = null)
	{
		string? version = IsKnownVersion(engineVersion) ? engineVersion.ToString() : null;

		File.WriteAllText(Path.Combine(folder, StampFileName), JsonSerializer.Serialize(new { engineVersion = version, files }));
	}

	// The files of a folder, relative to it with / as the separator, except the stamp.
	private static List<string> ListFiles(string folder)
		=> [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(file => ToManifestPath(Path.GetRelativePath(folder, file))).Where(static file => !IsStamp(file)).Order(StringComparer.OrdinalIgnoreCase)];

	private static string ToManifestPath(string relativePath)
		=> relativePath.Replace(Path.DirectorySeparatorChar, '/');

	private static string FromManifestPath(string manifestPath)
		=> manifestPath.Replace('/', Path.DirectorySeparatorChar);

	private static bool IsStamp(string relativePath)
		=> string.Equals(relativePath, StampFileName, StringComparison.OrdinalIgnoreCase);

	private static bool HoldsOnlyManifestFiles(string folder)
	{
		if (!TryReadManifest(folder, out HashSet<string>? manifest) || manifest is null)
			return false;

		try
		{
			return ListFiles(folder).All(manifest.Contains);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	private static void SwapIn(string temporaryPath, string outputPath, IReadOnlyList<string> manifest)
	{
		string? replaced = null;

		if (Directory.Exists(outputPath))
		{
			replaced = outputPath + ReplacedFolderPrefix[ApiFolderName.Length..] + Guid.NewGuid().ToString("N");
			Directory.Move(outputPath, replaced);
		}

		try
		{
			Directory.Move(temporaryPath, outputPath);
		}
		catch
		{
			// The old folder goes back, so a swap that fails leaves what was there.
			if (replaced is not null)
				Directory.Move(replaced, outputPath);

			throw;
		}

		if (replaced is not null)
			RetireReplaced(replaced, outputPath, manifest);
	}

	// The files of the author in the old folder (the ones that its manifest does not list) go into the new folder, and what is left of the old folder is deleted. A file that cannot be
	// moved keeps the old folder, renamed, with a warning: nothing of the author is ever deleted. An old folder without a manifest (an earlier TombIDE, or none) cannot tell its own files
	// from the author's, so only what the new generation writes again counts as ours there.
	private static void RetireReplaced(string replaced, string outputPath, IReadOnlyList<string> manifest)
	{
		_ = TryReadManifest(replaced, out HashSet<string>? oldManifest);

		HashSet<string> ours = oldManifest ?? new HashSet<string>(manifest, StringComparer.OrdinalIgnoreCase);
		List<string> kept = [];
		List<string> failed = [];

		try
		{
			foreach (string relative in ListFiles(replaced).Where(file => !ours.Contains(file)))
			{
				if (TryMoveIntoFolder(Path.Combine(replaced, FromManifestPath(relative)), outputPath, relative))
					kept.Add(relative);
				else
					failed.Add(relative);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The old API folder could not be read, so it was kept as {0}.", replaced);

			return;
		}

		if (kept.Count > 0)
			s_logger.Info("Kept {0} file(s) of the author in the API folder: {1}", kept.Count, string.Join(", ", kept));

		if (failed.Count > 0)
		{
			s_logger.Warn("{0} file(s) of the author could not be moved into the new API folder, so the old folder was kept as {1}: {2}", failed.Count, replaced, string.Join(", ", failed));

			return;
		}

		// What is left is the generated files of the old version. A folder that cannot be deleted now (a language server holds a file) holds only manifest files and is removed by the next open.
		TryDelete(replaced);
	}

	// Moves a file of the author into the new folder at the same relative path; a path that the new generation wrote too keeps the file of the author beside it, with ".user" added.
	private static bool TryMoveIntoFolder(string source, string folder, string relative)
	{
		try
		{
			string destination = Path.Combine(folder, FromManifestPath(relative));

			_ = Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

			for (int attempt = 0; File.Exists(destination); attempt++)
				destination = Path.Combine(folder, FromManifestPath(relative)) + ".user" + (attempt == 0 ? string.Empty : attempt.ToString());

			File.Move(source, destination);

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "A file of the author could not be moved into the new API folder: {0}", relative);

			return false;
		}
	}

	private static void TryDelete(string folder)
	{
		try
		{
			if (Directory.Exists(folder))
				Directory.Delete(folder, recursive: true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A leftover temporary folder is removed by a later open.
		}
	}

	/// <summary>
	/// Copies the <c>.luarc.json</c> of TombIDE into the script root directory of a Tomb Engine project.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="overwrite">Whether a <c>.luarc.json</c> that the project has is replaced.</param>
	/// <param name="sourceDirectory">The folder with the <c>.luarc.json</c>, or <see langword="null"/> for the TEN folder of TombIDE.</param>
	/// <returns><see langword="true"/> when the file was written.</returns>
	public static bool CopyLuarc(IGameProject project, bool overwrite, string? sourceDirectory = null)
	{
		if (project.GameVersion != TRVersion.Game.TombEngine)
			return false;

		string luarcPath = Path.Combine(sourceDirectory ?? DefaultPaths.TENApiDirectory, LuarcFileName);
		string luarcTargetPath = Path.Combine(project.GetScriptRootDirectory(), LuarcFileName);

		if (!File.Exists(luarcPath) || (!overwrite && File.Exists(luarcTargetPath)))
			return false;

		File.Copy(luarcPath, luarcTargetPath, overwrite);

		return true;
	}
}
