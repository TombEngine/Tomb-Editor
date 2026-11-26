using System;
using System.Diagnostics;
using System.IO;

namespace TombIDE.Core.Engines;

/// <summary>
/// Reads the installed version of an engine from its files, the way its <see cref="VersionSource"/> says.
/// </summary>
public static class InstalledVersionReader
{
	/// <summary>The version of an engine that cannot be read, so that a project with a broken executable still opens.</summary>
	public static readonly Version Unknown = new(0, 0);

	/// <summary>
	/// Reads the installed version.
	/// </summary>
	/// <param name="engine">The engine.</param>
	/// <param name="engineRoot">The engine folder of the project.</param>
	/// <returns>The version; <see cref="Unknown"/> when the file or its version is missing or has a text that is not a version.</returns>
	public static Version Read(EngineDefinition engine, string engineRoot)
	{
		VersionSource source = engine.InstalledVersion;

		if (source.Constant is not null)
			return source.Constant;

		string? file = source.FileName is null
			? EngineExecutables.Find(engine, engineRoot)
			: Path.Combine(engineRoot, source.FileName);

		if (file is null)
			return Unknown;

		try
		{
			FileVersionInfo info = FileVersionInfo.GetVersionInfo(file);
			string? text = source.Field == VersionField.FileVersion ? info.FileVersion : info.ProductVersion;

			return text is null ? Unknown : Parse(text, source);
		}
		catch (Exception exception) when (exception is IOException or FormatException or ArgumentException or OverflowException or UnauthorizedAccessException)
		{
			return Unknown;
		}
	}

	private static Version Parse(string text, VersionSource source) => source.Format switch
	{
		VersionFormat.SeparatorsNormalized => Version.Parse(text.Replace(" ", string.Empty).Replace(',', '.')),
		VersionFormat.Trx => TrxVersionParser.Parse(text, source.LegacyPrefix),
		_ => Version.Parse(text)
	};
}
