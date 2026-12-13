using Nickelony.Toolkit.Localization;
using NLog;
using System.IO;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The texts of the new TombIDE: one <see cref="Localizer"/> of the Toolkit over the language files of TombLib.WPF (<c>Resources\Localization\&lt;language&gt;\TombIDE.json</c>), which the
/// view models read by key and the views read through the <c>Localize</c> markup extension of the Toolkit.
/// </summary>
/// <remarks>
/// The other applications of the repository, and the Scripting Studio inside this one, read the same files through <see cref="TombLib.WPF.AppLocalization"/>, the adapter of TombLib.WPF
/// over another localizer of the Toolkit. The language is the one that adapter loaded at the start (<c>WPFInitializer</c>), so that there is one current language.
/// </remarks>
public static class ShellLocalization
{
	private const string FileName = "TombIDE";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Makes the localizer, with the language that <see cref="TombLib.WPF.AppLocalization"/> has loaded.
	/// </summary>
	/// <returns>The localizer, with <see cref="Localizer.IssueReported"/> written to the log.</returns>
	public static Localizer Create()
	{
		string language = TombLib.WPF.AppLocalization.Instance.LanguageTag?.ToLowerInvariant() ?? "en";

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

	// The files are next to TombLib.WPF.dll, as the localization adapter of that library looks for them.
	private static string FindFolder()
		=> Path.Combine(Path.GetDirectoryName(typeof(TombLib.WPF.AppLocalization).Assembly.Location) ?? string.Empty, "Resources", "Localization");
}
