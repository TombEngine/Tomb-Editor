using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.Core.Engines;

namespace TombIDE.Core.PluginManager;

/// <summary>
/// Finds the plugins of a plugins folder and reads what each of them says about itself. Nothing here writes.
/// </summary>
internal static class PluginReader
{
	/// <summary>
	/// Lists the plugins: the folders of the plugins folder that have a library in them. The plugins are in alphabetical order of their names (Spec 2.6), a folder with no library is not a
	/// plugin, and a folder with several libraries is the plugin of the first one.
	/// </summary>
	/// <param name="pluginsFolder">The plugins folder of the project.</param>
	/// <param name="engineFolder">The engine folder, to tell which plugins are deployed.</param>
	/// <param name="layout">The files of a plugin.</param>
	/// <returns>The plugins; an empty list when the plugins folder is not there.</returns>
	public static IReadOnlyList<PluginInfo> List(string pluginsFolder, string engineFolder, PluginLayout layout)
		=> [.. FolderReader.GetFolders(pluginsFolder)
			.Select(folder => Read(folder, engineFolder, layout))
			.OfType<PluginInfo>()
			.OrderBy(static plugin => plugin.Name, StringComparer.CurrentCultureIgnoreCase)
			.ThenBy(static plugin => plugin.DllFileName, StringComparer.OrdinalIgnoreCase)];

	/// <summary>
	/// Reads the plugin in a folder.
	/// </summary>
	/// <param name="pluginFolder">The plugin folder.</param>
	/// <param name="engineFolder">The engine folder, to tell whether the plugin is deployed.</param>
	/// <param name="layout">The files of a plugin.</param>
	/// <returns>The plugin, or <see langword="null"/> when the folder has no library.</returns>
	public static PluginInfo? Read(string pluginFolder, string engineFolder, PluginLayout layout)
	{
		if (FolderReader.GetFiles(pluginFolder, layout.DllPattern).Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault() is not { } dllPath)
			return null;

		string baseName = Path.GetFileNameWithoutExtension(dllPath);
		(string? description, PluginDescriptionFormat format) = ReadDescription(Path.Combine(pluginFolder, baseName), layout);

		return new PluginInfo(
			dllPath,
			Path.GetFullPath(pluginFolder),
			ReadDisplayName(Path.Combine(pluginFolder, baseName + layout.NameFileExtension), layout.NameLinePrefix),
			description,
			FindLogo(pluginFolder, layout),
			IsDeployed(dllPath, engineFolder),
			format);
	}

	/// <summary>
	/// Tells whether the engine folder has this version of a library: a file of the same name, size and time of the last change (copying a file keeps its time).
	/// </summary>
	/// <param name="dllPath">The library of the plugin.</param>
	/// <param name="engineFolder">The engine folder.</param>
	/// <returns><see langword="true"/> when the library is deployed.</returns>
	public static bool IsDeployed(string dllPath, string engineFolder)
	{
		var deployed = new FileInfo(Path.Combine(engineFolder, Path.GetFileName(dllPath)));
		var source = new FileInfo(dllPath);

		return deployed.Exists && source.Exists && deployed.Length == source.Length && deployed.LastWriteTimeUtc == source.LastWriteTimeUtc;
	}

	private static string? ReadDisplayName(string nameFile, string prefix)
	{
		if (!File.Exists(nameFile))
			return null;

		try
		{
			string? line = File.ReadLines(nameFile).FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal));
			string name = line is null ? string.Empty : line[prefix.Length..].Trim();

			return name.Length == 0 ? null : name;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	// The description is the file named after the library whose extension says what it is: .md is Markdown and .txt is plain text, and a plugin that ships both shows the Markdown. The text is never
	// looked at to tell them apart. A Markdown file with no text in it does not hide the plain one.
	private static (string? Text, PluginDescriptionFormat Format) ReadDescription(string pathWithoutExtension, PluginLayout layout)
	{
		if (ReadText(pathWithoutExtension + layout.MarkdownDescriptionExtension) is { } markdown)
			return (markdown, PluginDescriptionFormat.Markdown);

		return (ReadText(pathWithoutExtension + layout.TextDescriptionExtension), PluginDescriptionFormat.PlainText);
	}

	private static string? ReadText(string file)
	{
		if (!File.Exists(file))
			return null;

		try
		{
			string text = File.ReadAllText(file);

			return string.IsNullOrWhiteSpace(text) ? null : text;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	// The first image file of the folder that really is an image: the user interface loads it, so a file that is only called .png is not offered.
	private static string? FindLogo(string pluginFolder, PluginLayout layout)
		=> FolderReader.GetFiles(pluginFolder, "*")
			.Where(file => layout.LogoExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
			.Order(StringComparer.OrdinalIgnoreCase)
			.FirstOrDefault(LooksLikeImage);

	private static bool LooksLikeImage(string file)
	{
		try
		{
			using FileStream stream = File.OpenRead(file);
			Span<byte> header = stackalloc byte[8];
			int read = stream.Read(header);

			return read >= 3
				&& (header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF                                      // JPEG
					|| read >= 8 && header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }) // PNG
					|| header[0] == 'B' && header[1] == 'M'                                                         // BMP
					|| header[0] == 'G' && header[1] == 'I' && header[2] == 'F');                                   // GIF
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}
}
