using System;
using System.IO;
using System.Reflection;
using System.Text;

namespace TombIDE.Core.Projects.Persistence;

/// <summary>
/// The facts about the <c>.trproj</c> format: its extension, the version that this IDE writes, and the schema that describes it.
/// </summary>
public static class TrprojFormat
{
	/// <summary>The extension of a project file, with the dot.</summary>
	public const string Extension = ".trproj";

	/// <summary>
	/// The format version that this IDE writes and reads. Version 1 was the XML format of the older releases, and version 2 was never released, so a file of either is
	/// not a JSON format 3 file.
	/// </summary>
	public const int CurrentVersion = 3;

	/// <summary>The version of the XML format of the older releases, which is migrated and never written.</summary>
	public const int LegacyXmlVersion = 1;

	private const string SchemaResourceName = "TombIDE.Core.trproj.schema.json";

	/// <summary>
	/// The JSON Schema of the current format, as the text of the file <c>trproj.schema.json</c> that ships with the code.
	/// </summary>
	/// <returns>The schema text.</returns>
	public static string ReadSchema()
	{
		using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(SchemaResourceName)
			?? throw new InvalidOperationException("The schema of the project file is not part of the assembly.");

		using var reader = new StreamReader(stream, Encoding.UTF8);

		return reader.ReadToEnd();
	}

	/// <summary>
	/// Tells the XML format of the older releases from the current format: a file whose first character that is not blank is <c>&lt;</c> is XML.
	/// </summary>
	/// <param name="text">The text of the file.</param>
	/// <returns>The format.</returns>
	public static ProjectFileFormat DetectFormat(string text)
	{
		foreach (char character in text)
		{
			if (char.IsWhiteSpace(character) || character == (char)0xFEFF)
				continue;

			return character == '<' ? ProjectFileFormat.LegacyXml : ProjectFileFormat.Json;
		}

		return ProjectFileFormat.Json;
	}
}

/// <summary>
/// The format of a project file.
/// </summary>
public enum ProjectFileFormat
{
	/// <summary>The JSON format, with a <c>formatVersion</c>.</summary>
	Json,

	/// <summary>The XML format of the older releases (version 1).</summary>
	LegacyXml
}
