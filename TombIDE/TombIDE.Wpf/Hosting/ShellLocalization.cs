using Nickelony.Toolkit.Localization;
using NLog;
using System.IO;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The texts of the new TombIDE: one <see cref="Localizer"/> of the Toolkit over the language files of TombLib.WPF (<c>Resources\Localization\&lt;language&gt;\TombIDE.json</c>), which the
/// view models read by key and the views read through the <c>Localize</c> markup extension of the Toolkit.
/// </summary>
/// <remarks>
/// The other applications of the repository, and the Scripting Studio inside this one, still read the same files through the localization service of TombLib.WPF. The language is
/// the one that service loaded at the start (<c>WPFInitializer</c>), so that there is one current language until the repository moves to the localizer of the Toolkit.
/// </remarks>
public static class ShellLocalization
{
	private const string FileName = "TombIDE";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Makes the localizer, with the language that the localization service of TombLib.WPF has loaded.
	/// </summary>
	/// <returns>The localizer, with <see cref="Localizer.IssueReported"/> written to the log.</returns>
	public static Localizer Create()
	{
		string language = TombLib.WPF.Localizer.Instance.Language?.ToLowerInvariant() ?? "en";

		return Create(FindFolder(), language);
	}

	/// <summary>
	/// Makes a localizer over a folder of languages.
	/// </summary>
	/// <param name="folder">The folder that holds one folder per language.</param>
	/// <param name="language">The language tag to load.</param>
	/// <returns>The localizer, with <see cref="Localizer.IssueReported"/> written to the log.</returns>
	public static Localizer Create(string folder, string language)
	{
		var localizer = new Localizer(new FolderLocalizationFileSource(folder), new LocalizerOptions { PreloadedFiles = [FileName] });

		localizer.IssueReported += (_, e) => s_logger.Warn(e.Issue.Message);

		_ = localizer.LoadLanguage(language);

		return localizer;
	}

	/// <summary>
	/// Makes a localizer the one that the <c>Localize</c> markup extension of the views reads. Call it before the first view loads.
	/// </summary>
	/// <param name="localizer">The localizer of the view models.</param>
	public static void Install(Localizer localizer)
		=> Localizer.Current = localizer;

	// The files are next to TombLib.WPF.dll, as the localization service of that library looks for them.
	private static string FindFolder()
		=> Path.Combine(Path.GetDirectoryName(typeof(TombLib.WPF.Localizer).Assembly.Location) ?? string.Empty, "Resources", "Localization");
}
