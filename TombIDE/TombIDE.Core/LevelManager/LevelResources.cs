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

	/// <summary>
	/// Lists the resources of a level the way the Resources tab shows them: every file that the main <c>.prj2</c> file names, also the one that is not there, which the tab marks.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <param name="prj2Path">The <c>.prj2</c> file to read, or <see langword="null"/> for the file that the level opens.</param>
	/// <param name="cancellationToken">A token that cancels the read before it starts.</param>
	/// <returns>The resources, in the order of the file; an empty listing when the file cannot be read or the level has none.</returns>
	public static Task<LevelResourceListing> ListAsync(ProjectLevel level, string? prj2Path = null, CancellationToken cancellationToken = default)
		=> Task.Run(() => List(prj2Path ?? LevelFiles.ResolveMain(level)), cancellationToken);

	private static LevelResourceList Read(string? prj2Path)
	{
		LevelResourceListing listing = List(prj2Path);

		return new LevelResourceList(Existing(listing.Textures), Existing(listing.Wads), Existing(listing.ImportedGeometry));
	}

	private static LevelResourceListing List(string? prj2Path)
	{
		if (prj2Path is null || !File.Exists(prj2Path))
			return LevelResourceListing.Empty;

		try
		{
			LevelSettings settings;

			using (var stream = new FileStream(prj2Path, FileMode.Open, FileAccess.Read, FileShare.Read))
				settings = Prj2Loader.LoadFromPrj2OnlySettings(prj2Path, stream);

			settings.LevelFilePath = prj2Path;

			return new LevelResourceListing(
				Describe(settings, settings.Textures.Select(static texture => texture.Path)),
				Describe(settings, settings.Wads.Select(static wad => wad.Path)),
				Describe(settings, settings.ImportedGeometries.Select(static geometry => geometry.Info.Path)));
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			// A file that the level editor cannot read (the loader reports it in many ways) has no resources to list; the list is empty, and the level can still be opened.
			s_logger.Warn(exception, "The resources of {0} could not be read.", prj2Path);
			return LevelResourceListing.Empty;
		}
	}

	private static IReadOnlyList<string> Existing(IReadOnlyList<LevelResourceFile> files)
		=> [.. files.Where(static file => file.Exists).Select(static file => file.Path)];

	private static IReadOnlyList<LevelResourceFile> Describe(LevelSettings settings, IEnumerable<string> paths)
		=> [.. paths.Select(path => settings.MakeAbsolute(path)).Select(static path => new LevelResourceFile(path, File.Exists(path)))];
}

/// <summary>
/// A file that a level names as a resource.
/// </summary>
/// <param name="Path">The absolute path of the file.</param>
/// <param name="Exists">Whether the file is there.</param>
public sealed record LevelResourceFile(string Path, bool Exists);

/// <summary>
/// The resource files that a level names, grouped as the Resources tab shows them, the files that are gone included.
/// </summary>
/// <param name="Textures">The texture files.</param>
/// <param name="Wads">The wad files; they open in the Wad Tool.</param>
/// <param name="ImportedGeometry">The imported geometry files.</param>
public sealed record LevelResourceListing(IReadOnlyList<LevelResourceFile> Textures, IReadOnlyList<LevelResourceFile> Wads, IReadOnlyList<LevelResourceFile> ImportedGeometry)
{
	/// <summary>A level without resources.</summary>
	public static readonly LevelResourceListing Empty = new([], [], []);

	/// <summary>Whether the level names no resource file.</summary>
	public bool IsEmpty => Textures.Count == 0 && Wads.Count == 0 && ImportedGeometry.Count == 0;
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
