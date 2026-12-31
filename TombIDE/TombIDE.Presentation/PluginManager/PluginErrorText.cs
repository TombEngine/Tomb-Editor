using Nickelony.Toolkit.Localization;
using System;
using System.IO;
using TombIDE.Core.PluginManager;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// Turns what Core says went wrong with a plugin into the sentence that the page shows. The exceptions carry the problem and what it is about; their own messages are for the log.
/// </summary>
/// <param name="text">The texts.</param>
public sealed class PluginErrorText(Localizer text)
{
	/// <summary>
	/// Describes a problem with a plugin.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>The sentence.</returns>
	public string Describe(PluginException exception)
	{
		// A file or a folder is named by its last part; the rest of a path is in the log. A folder to allow in an antivirus is named in full, because the last part says nothing about where it is.
		string detail = exception.Detail is not { Length: > 0 } path
			? string.Empty
			: exception.Problem == PluginProblem.FileBlocked
				? path
				: Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
		string reason = exception.InnerException?.Message ?? string.Empty;

		return text.Format("TombIDE.Shell.PluginManager.Error." + exception.Problem, detail, reason);
	}

	/// <summary>
	/// Describes any exception that an operation on a plugin can end with.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>The sentence.</returns>
	public string Describe(Exception exception) => exception switch
	{
		PluginException plugin => Describe(plugin),
		_ => text.Format("TombIDE.Shell.PluginManager.Error.Other", exception.Message)
	};
}
