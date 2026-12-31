using Nickelony.Toolkit.Localization;
using System;
using System.IO;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The date of a file as the grids of the Level Manager show it: "Today 10:42", "Yesterday 21:05", or the date.
/// </summary>
internal static class LevelDateText
{
	/// <summary>
	/// Describes when a file was changed.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="path">The file.</param>
	/// <param name="now">The time now, in the local time zone.</param>
	/// <returns>The text; empty when the file cannot be read.</returns>
	public static string Describe(Localizer text, string path, DateTime now)
	{
		DateTime time;

		try
		{
			time = File.GetLastWriteTime(path);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return string.Empty;
		}

		if (time.Date == now.Date)
			return text.Format("TombIDE.Shell.LevelManager.Details.Today", time);

		return time.Date == now.Date.AddDays(-1) ? text.Format("TombIDE.Shell.LevelManager.Details.Yesterday", time) : text.Format("TombIDE.Shell.LevelManager.Details.Date", time);
	}
}
