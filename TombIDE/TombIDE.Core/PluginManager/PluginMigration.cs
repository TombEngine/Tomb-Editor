using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;

namespace TombIDE.Core.PluginManager;

/// <summary>
/// Fills the plugins folder of a project that has none yet with the plugins of an older install: older versions of the IDE kept the plugins inside the IDE, and a copy of them in a
/// <c>plugins.parc</c> file next to the engine (the PARC migration). The libraries that the engine folder has say which plugins the project uses. A project whose plugins folder already has
/// files is left alone.
/// </summary>
internal sealed class PluginMigration
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IArchiveExtractor _extractor;
	private readonly PluginServiceOptions _options;

	public PluginMigration(IArchiveExtractor extractor, PluginServiceOptions options)
	{
		_extractor = extractor;
		_options = options;
	}

	/// <summary>
	/// Makes the plugins folder, and fills it when it was not there or had no file in it.
	/// </summary>
	/// <param name="pluginsFolder">The plugins folder of the project.</param>
	/// <param name="engineFolder">The engine folder.</param>
	/// <param name="layout">The files of a plugin.</param>
	/// <param name="cancellationToken">A token that stops the migration between two plugins.</param>
	/// <returns>The plugins that were taken; empty when the plugins folder had files, or there was nothing to take.</returns>
	public async Task<PluginMigrationResult> RunAsync(string pluginsFolder, string engineFolder, PluginLayout layout, CancellationToken cancellationToken)
	{
		if (Directory.Exists(pluginsFolder) && Directory.EnumerateFiles(pluginsFolder, "*", SearchOption.AllDirectories).Any())
			return new([], []);

		_ = Directory.CreateDirectory(pluginsFolder);

		string[] names = [.. FolderReader.GetFiles(engineFolder, layout.DllPattern).Select(Path.GetFileNameWithoutExtension).OfType<string>().Order(StringComparer.OrdinalIgnoreCase)];

		if (names.Length == 0)
			return new([], []);

		IReadOnlyList<string> fromArchive = await TakeFromArchiveAsync(pluginsFolder, Path.Combine(engineFolder, layout.LegacyArchiveName ?? string.Empty), names, layout, cancellationToken).ConfigureAwait(false);
		IReadOnlyList<string> fromIde = TakeFromIde(pluginsFolder, names, cancellationToken);

		// The plugins of the IDE come after the ones of the archive and win; a plugin that both had is listed under the IDE only.
		return new([.. fromArchive.Except(fromIde, StringComparer.OrdinalIgnoreCase)], fromIde);
	}

	private async Task<IReadOnlyList<string>> TakeFromArchiveAsync(string pluginsFolder, string archivePath, string[] names, PluginLayout layout, CancellationToken cancellationToken)
	{
		var taken = new List<string>();

		if (layout.LegacyArchiveName is null || !File.Exists(archivePath))
			return taken;

		try
		{
			using ZipArchive archive = ZipFile.OpenRead(archivePath);

			foreach (string name in names)
			{
				cancellationToken.ThrowIfCancellationRequested();

				// The archive was made with backslashes in its entry names: the first part of the name is the folder of the plugin.
				ZipArchiveEntry[] entries = [.. archive.Entries.Where(entry => entry.FullName.Split('\\', '/')[0].Equals(name, StringComparison.OrdinalIgnoreCase))];

				if (entries.Length == 0)
					continue;

				_ = await _extractor.ExtractAsync(entries, pluginsFolder, cancellationToken: cancellationToken).ConfigureAwait(false);
				taken.Add(name);
			}
		}
		catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
		{
			// A broken archive of an older version does not keep the project from opening: the plugins that it had are not taken.
			s_logger.Warn(exception, "The plugin archive \"" + archivePath + "\" could not be read; its plugins were not taken.");
		}

		return taken;
	}

	private IReadOnlyList<string> TakeFromIde(string pluginsFolder, string[] names, CancellationToken cancellationToken)
	{
		var taken = new List<string>();

		if (!Directory.Exists(_options.BundledPluginsDirectory))
			return taken;

		string[] bundled = [.. FolderReader.GetFolders(_options.BundledPluginsDirectory)];

		foreach (string name in names)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (bundled.FirstOrDefault(folder => Path.GetFileName(folder).Equals(name, StringComparison.Ordinal)) is not { } source)
				continue;

			PluginInstaller.Merge(source, Path.Combine(pluginsFolder, Path.GetFileName(source)));
			taken.Add(name);
		}

		return taken;
	}
}
