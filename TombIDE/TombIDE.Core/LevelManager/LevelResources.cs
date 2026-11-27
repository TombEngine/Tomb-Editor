using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// The resource files of a level ([LEVEL-RESOURCES]): the textures, wads and imported geometry that the main <c>.prj2</c> file of the level names. Only the settings of the file are
/// read (the rooms and the textures are not loaded), so the list is quick for a large level.
/// </summary>
public static class LevelResources
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Reads the resources of a level.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <param name="prj2Path">The <c>.prj2</c> file to read, or <see langword="null"/> for the file that the level opens.</param>
	/// <param name="cancellationToken">A token that cancels the read before it starts.</param>
	/// <returns>The resources that are there; a resource that the file names and that does not exist is left out. An empty list when the file cannot be read or the level has none.</returns>
	public static Task<LevelResourceList> ReadAsync(ProjectLevel level, string? prj2Path = null, CancellationToken cancellationToken = default)
		=> Task.Run(() => Read(prj2Path ?? LevelFiles.ResolveMain(level)), cancellationToken);

	private static LevelResourceList Read(string? prj2Path)
	{
		if (prj2Path is null || !File.Exists(prj2Path))
			return LevelResourceList.Empty;

		try
		{
			LevelSettings settings;

			using (var stream = new FileStream(prj2Path, FileMode.Open, FileAccess.Read, FileShare.Read))
				settings = Prj2Loader.LoadFromPrj2OnlySettings(prj2Path, stream);

			settings.LevelFilePath = prj2Path;

			return new LevelResourceList(
				Existing(settings, settings.Textures.Select(static texture => texture.Path)),
				Existing(settings, settings.Wads.Select(static wad => wad.Path)),
				Existing(settings, settings.ImportedGeometries.Select(static geometry => geometry.Info.Path)));
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			// A file that the level editor cannot read (the loader reports it in many ways) has no resources to list; the list is empty, and the level can still be opened.
			s_logger.Warn(exception, "The resources of {0} could not be read.", prj2Path);
			return LevelResourceList.Empty;
		}
	}

	private static IReadOnlyList<string> Existing(LevelSettings settings, IEnumerable<string> paths)
		=> [.. paths.Select(path => settings.MakeAbsolute(path)).Where(File.Exists)];
}

/// <summary>
/// The resource files of a level, grouped as the Resources tab shows them.
/// </summary>
/// <param name="Textures">The texture files.</param>
/// <param name="Wads">The wad files; they open in the Wad Tool.</param>
/// <param name="ImportedGeometry">The imported geometry files.</param>
public sealed record LevelResourceList(IReadOnlyList<string> Textures, IReadOnlyList<string> Wads, IReadOnlyList<string> ImportedGeometry)
{
	/// <summary>A level without resources.</summary>
	public static readonly LevelResourceList Empty = new([], [], []);

	/// <summary>Whether the level has no resource files.</summary>
	public bool IsEmpty => Textures.Count == 0 && Wads.Count == 0 && ImportedGeometry.Count == 0;
}
