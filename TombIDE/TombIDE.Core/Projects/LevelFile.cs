using Nickelony.Toolkit.AtomicFiles;
using System.IO;
using System.Text;
using System.Threading;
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
	private static readonly AtomicFileWriter s_writer = new();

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

	/// <summary>
	/// Writes a <c>.trlvl</c> file in the form that the older releases write, so that both can read it. A file that is there is replaced, and the file is never left half written.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <param name="name">The name of the level.</param>
	/// <param name="startupFile">The name of the <c>.prj2</c> file that the level opens, or <see langword="null"/> for the file that was changed last.</param>
	/// <exception cref="IOException">The file cannot be written.</exception>
	public static void Write(string path, string name, string? startupFile)
	{
		XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
		XNamespace xsd = "http://www.w3.org/2001/XMLSchema";

		var root = new XElement(
			"LevelProject",
			new XAttribute(XNamespace.Xmlns + "xsi", xsi),
			new XAttribute(XNamespace.Xmlns + "xsd", xsd),
			new XAttribute("FileFormatVersion", "1.0"),
			new XElement("Name", name));

		if (!string.IsNullOrWhiteSpace(startupFile))
			root.Add(new XElement("StartupFile", startupFile));

		var settings = new XmlWriterSettings { Indent = true, IndentChars = "\t", Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false) };

		// The content is built first and published whole; a blocking wait is safe, because the writer does not resume on the context of the caller.
		using var content = new MemoryStream();

		using (XmlWriter writer = XmlWriter.Create(content, settings))
			new XDocument(new XDeclaration("1.0", "utf-8", null), root).Save(writer);

		s_writer.WriteAsync(path, content.ToArray(), AtomicWriteOptions.Default, CancellationToken.None).GetAwaiter().GetResult().ThrowIfNotWritten(path);
	}
}
