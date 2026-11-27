using System;
using System.IO;

namespace TombIDE.Core.Hosting;

/// <summary>
/// The folder that holds the configuration of the new IDE (plan section 4): the list of projects, and what the shell keeps between two runs.
/// </summary>
/// <remarks>
/// <para>
/// Until phase 9 both IDEs build into one folder and the old IDE keeps <c>Configs/TombIDEProjects.xml</c> there. It drops the projects that it cannot read and writes the file
/// again, so the new IDE must never read or write it. The folder is therefore chosen in this order: the switch <c>--config-dir</c>, the environment variable
/// <c>TOMBIDE_WPF_CONFIG_DIR</c>, and a folder of its own in the application data of the user (<c>%APPDATA%\TombIDE\WpfPreview</c>, beside the settings of the Scripting Studio and never
/// below the program folder). A folder that is the <c>Configs</c> folder of the program is refused, whatever way it was named.
/// </para>
/// <para>
/// Phase 9 removes the override: the new IDE becomes <c>TombIDE.exe</c> and uses <c>Configs</c>.
/// </para>
/// </remarks>
public static class ConfigFolder
{
	/// <summary>The environment variable that names the configuration folder when the command line does not.</summary>
	public const string EnvironmentVariable = "TOMBIDE_WPF_CONFIG_DIR";

	/// <summary>The name of the configuration folder of the old IDE, below its program folder.</summary>
	public const string LegacyFolderName = "Configs";

	/// <summary>
	/// Gets the folder of the new IDE in the application data of the user, which no old release uses.
	/// </summary>
	/// <returns>The folder; it is not created.</returns>
	public static string DefaultFolder()
		=> Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TombIDE", "WpfPreview");

	/// <summary>
	/// Chooses the configuration folder.
	/// </summary>
	/// <param name="fromCommandLine">The folder that <c>--config-dir</c> names, or <see langword="null"/>.</param>
	/// <param name="programDirectory">The folder of the executable, which holds the folder of the old IDE.</param>
	/// <param name="getEnvironmentVariable">Reads an environment variable; <see langword="null"/> uses the environment of the process.</param>
	/// <param name="defaultFolder">The folder that is used when nothing names one; <see langword="null"/> uses <see cref="DefaultFolder"/>.</param>
	/// <returns>The full path of the folder, which is not created.</returns>
	/// <exception cref="ConfigFolderException">The folder is the configuration folder of the old IDE.</exception>
	public static string Resolve(string? fromCommandLine, string programDirectory, Func<string, string?>? getEnvironmentVariable = null, string? defaultFolder = null)
	{
		string? named = !string.IsNullOrWhiteSpace(fromCommandLine)
			? fromCommandLine
			: (getEnvironmentVariable ?? Environment.GetEnvironmentVariable)(EnvironmentVariable);

		string folder = Path.GetFullPath(string.IsNullOrWhiteSpace(named) ? defaultFolder ?? DefaultFolder() : named.Trim().Trim('"'));

		if (IsLegacyFolder(folder, programDirectory))
			throw new ConfigFolderException(folder);

		return folder;
	}

	/// <summary>
	/// Tells whether a folder is the configuration folder of the old IDE.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <param name="programDirectory">The folder of the executable.</param>
	/// <returns><see langword="true"/> for <c>&lt;program folder&gt;/Configs</c>, compared without regard to case or to a trailing separator.</returns>
	public static bool IsLegacyFolder(string folder, string programDirectory)
	{
		string legacy = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(programDirectory, LegacyFolderName)));

		return string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)), legacy, StringComparison.OrdinalIgnoreCase);
	}
}

/// <summary>
/// The configuration folder that was named is the one of the old IDE, which the new IDE must not touch before phase 9.
/// </summary>
public sealed class ConfigFolderException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="folder">The folder that was named.</param>
	public ConfigFolderException(string folder)
		: base("The folder " + folder + " is the configuration folder of the old TombIDE, which the new one does not use yet.")
		=> Folder = folder;

	/// <summary>Gets the folder that was named.</summary>
	public string Folder { get; }
}
