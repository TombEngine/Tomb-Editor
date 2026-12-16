using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace TombIDE.Core.Settings.LegacyImport;

/// <summary>
/// Reads the two XML files that the old TombIDE kept in its <c>Configs</c> folder: the list of projects and the configuration. A file that is not valid XML is logged and skipped, since
/// reading it again would not help; a file that cannot be read now throws, so that the import is tried again on the next start.
/// </summary>
public static class LegacyTombIdeReader
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Reads the list of projects: a serialized list of strings, one project file path each.
	/// </summary>
	/// <param name="file">The path of <c>TombIDEProjects.xml</c>.</param>
	/// <returns>The paths, in order; <see langword="null"/> when the file is not valid.</returns>
	/// <exception cref="IOException">The file cannot be read now.</exception>
	/// <exception cref="UnauthorizedAccessException">Access to the file is denied now.</exception>
	public static IReadOnlyList<string>? ReadProjects(string file)
	{
		if (Load(file) is not { } document)
			return null;

		return [.. document.Root?.Elements().Where(static element => element.Name.LocalName == "string").Select(static element => element.Value.Trim()).Where(static path => path.Length > 0) ?? []];
	}

	/// <summary>
	/// Reads the configuration: the settings that the new IDE has a place for.
	/// </summary>
	/// <param name="file">The path of <c>TombIDEConfiguration.xml</c>.</param>
	/// <returns>The settings; <see langword="null"/> when the file is not valid.</returns>
	/// <exception cref="IOException">The file cannot be read now.</exception>
	/// <exception cref="UnauthorizedAccessException">Access to the file is denied now.</exception>
	public static LegacyTombIdeConfiguration? ReadConfiguration(string file)
	{
		if (Load(file)?.Root is not { } root)
			return null;

		string? Text(string name)
			=> root.Element(name)?.Value.Trim() is { Length: > 0 } text ? text : null;

		bool Flag(string name)
			=> bool.TryParse(Text(name), out bool value) && value;

		IReadOnlyList<string> pinned = [.. root.Element("PinnedProgramPaths")?.Elements().Select(static element => element.Value.Trim()).Where(static path => path.Length > 0) ?? []];
		XElement? size = root.Element("IDE_WindowSize");

		return new LegacyTombIdeConfiguration
		{
			PinnedProgramPaths = pinned,
			VsCodePath = Text("VSCodePath"),
			DoNotAskToInstallLuaExtension = Flag("DoNotAskToInstallLuaExtension"),
			StandardAspectRatioPreviewEnabled = Flag("StandardAspectRatioPreviewEnabled"),
			RememberedProject = Text("RememberedProject"),
			OpenMaximized = Flag("IDE_OpenMaximized"),
			WindowWidth = ReadInt(size, "Width", LegacyTombIdeConfiguration.DefaultWindowWidth),
			WindowHeight = ReadInt(size, "Height", LegacyTombIdeConfiguration.DefaultWindowHeight)
		};
	}

	private static int ReadInt(XElement? parent, string name, int fallback)
		=> int.TryParse(parent?.Element(name)?.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value > 0 ? value : fallback;

	private static XDocument? Load(string file)
	{
		try
		{
			using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });

			return XDocument.Load(reader);
		}
		catch (XmlException exception)
		{
			s_logger.Warn(exception, "The old TombIDE settings file {0} is not valid XML; it is not imported.", file);

			return null;
		}
	}
}
