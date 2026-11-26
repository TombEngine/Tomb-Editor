using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace TombIDE.Core.Projects;

/// <summary>
/// What a <c>.trlvl</c> file says about a level: the file that sits in the folder of a level and names it.
/// </summary>
/// <param name="Name">The name of the level.</param>
/// <param name="StartupFile">The name of the <c>.prj2</c> file that the level opens, or <see langword="null"/> for the file that was changed last.</param>
public sealed record LevelFile(string Name, string? StartupFile)
{
	/// <summary>The name of the file that a new level gets.</summary>
	public const string DefaultFileName = "project.trlvl";

	/// <summary>
	/// Reads a <c>.trlvl</c> file. The file is not changed.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <returns>The level. A file without a name gives the name of its folder.</returns>
	/// <exception cref="IOException">The file cannot be read.</exception>
	/// <exception cref="XmlException">The file is not XML, or its root is not <c>LevelProject</c>.</exception>
	public static LevelFile Read(string path)
	{
		var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

		using XmlReader reader = XmlReader.Create(path, settings);

		XElement root = XDocument.Load(reader).Root ?? throw new XmlException("The level file has no content.");

		if (root.Name.LocalName != "LevelProject")
			throw new XmlException("The level file does not describe a level: its root is " + root.Name.LocalName + ".");

		string? name = root.Element("Name")?.Value;
		string? startupFile = root.Element("StartupFile")?.Value;

		return new(
			string.IsNullOrWhiteSpace(name) ? Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(path))) ?? string.Empty : name,
			string.IsNullOrWhiteSpace(startupFile) ? null : startupFile);
	}
}
