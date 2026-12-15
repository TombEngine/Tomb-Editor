using System;
using System.IO;
using TombLib.Utils;

namespace TombIDE.Core.Hosting;

/// <summary>
/// The folder that holds the configuration of the IDE (plan section 4): the list of projects, and what the shell keeps between two runs.
/// </summary>
/// <remarks>
/// <para>
/// An install of an older release has the old IDE in the program folder, and that old IDE keeps <c>Configs/TombIDEProjects.xml</c> there. It drops the projects that it cannot
/// read and writes the file again, so this IDE must never read or write it. The folder is therefore chosen in this order: the switch <c>--config-dir</c>, the environment variable
/// <c>TOMBIDE_CONFIG_DIR</c> (or <c>TOMBIDE_WPF_CONFIG_DIR</c>, its name while the project was called TombIDE.Wpf), and the folder of TombIDE in the user data of the suite
/// (<c>%AppData%\TombEditor\TombIDE</c>, <see cref="SuiteUserData"/>), never below the program folder, which an update replaces. A folder that is the <c>Configs</c> folder of the program is refused, whatever way it was named.
/// </para>
/// <para>
/// The preview of this IDE kept its folder in <c>%AppData%\TombIDE\WpfPreview</c>; the first start copies it (<see cref="SuiteDataMigration"/>).
/// </para>
/// </remarks>
public static class ConfigFolder
{
	/// <summary>The environment variable that names the configuration folder when the command line does not.</summary>
	public const string EnvironmentVariable = "TOMBIDE_CONFIG_DIR";

	/// <summary>The former name of <see cref="EnvironmentVariable"/>, still read when the new name is not set, because developers may have it set.</summary>
	public const string LegacyEnvironmentVariable = "TOMBIDE_WPF_CONFIG_DIR";

	/// <summary>The name of the configuration folder of the old IDE, below its program folder.</summary>
	public const string LegacyFolderName = "Configs";

	/// <summary>
	/// Gets the folder of the IDE in the user data of the suite (<c>%AppData%\TombEditor\TombIDE</c>), which no old release uses.
	/// </summary>
	/// <returns>The folder; it is not created.</returns>
	public static string DefaultFolder()
		=> SuiteUserData.GetToolFolder(SuiteUserData.TombIDE);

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
		Func<string, string?> readEnvironmentVariable = getEnvironmentVariable ?? Environment.GetEnvironmentVariable;

		string? named = fromCommandLine;

		if (string.IsNullOrWhiteSpace(named))
			named = readEnvironmentVariable(EnvironmentVariable);

		// Developers may still have the former variable set, from when the project was called TombIDE.Wpf.
		if (string.IsNullOrWhiteSpace(named))
			named = readEnvironmentVariable(LegacyEnvironmentVariable);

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
		return FolderPaths.IsSame(folder, Path.Combine(programDirectory, LegacyFolderName));
	}
}

/// <summary>
/// The configuration folder that was named is the one of the old IDE, which this IDE must not touch. The message is for the log; the shell shows the localized text of
/// <c>TombIDE.Shell.ConfigFolder.IsLegacy</c> with <see cref="Folder"/>.
/// </summary>
public sealed class ConfigFolderException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="folder">The folder that was named.</param>
	public ConfigFolderException(string folder)
		: base("The folder " + folder + " is the configuration folder of the old TombIDE, which writes its own files there.")
		=> Folder = folder;

	/// <summary>Gets the folder that was named.</summary>
	public string Folder { get; }
}
