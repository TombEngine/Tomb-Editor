using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Windows.Data;

namespace TombLib.WPF;

/// <summary>
/// The texts of the suite: an adapter over one <see cref="Localizer"/> of the Toolkit that reads the language files of TombLib.WPF
/// (<c>Resources\Localization\&lt;language&gt;\*.json</c>) and resolves keys as the suite always has.
/// </summary>
/// <remarks>
/// <para>
/// A key is <c>{file}.{component}.{key}</c>. When a key has three segments or more, the component drops one of the suffixes
/// <c>View</c>, <c>Window</c>, <c>Page</c> or <c>Dialog</c>, so <c>TombEditor.MainWindow.Title</c> reads <c>TombEditor.Main.Title</c>.
/// The Toolkit drops suffixes only when it scopes a type, so <see cref="ResolveKey"/> applies the rule of the suite to every key first.
/// </para>
/// <para>
/// The indexer raises <see cref="INotifyPropertyChanged.PropertyChanged"/> when the language changes, so a binding to it refreshes.
/// </para>
/// </remarks>
public sealed class AppLocalization : INotifyPropertyChanged
{
	private static readonly string[] s_componentSuffixes = ["View", "Window", "Page", "Dialog"];
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly Lazy<AppLocalization> s_instance = new(() => new AppLocalization(CreateLocalizer(FindFolder())));

	/// <summary>
	/// The files that load with a language, so the first lookup finds them in memory. The others load on their first lookup.
	/// </summary>
	public static IReadOnlyList<string> PreloadedFiles { get; } = ["Common", "TombEditor", "TombIDE", "TombLib", "WadTool"];

	/// <summary>
	/// Wraps a localizer of the Toolkit.
	/// </summary>
	/// <param name="localizer">The localizer that reads the files.</param>
	public AppLocalization(Localizer localizer)
	{
		Localizer = localizer;
		((INotifyPropertyChanged)localizer).PropertyChanged += OnLocalizerPropertyChanged;
	}

	/// <summary>
	/// The adapter that every view of the suite reads, over the language files beside TombLib.WPF.dll.
	/// </summary>
	public static AppLocalization Instance => s_instance.Value;

	/// <summary>
	/// The localizer of the Toolkit that this adapter reads.
	/// </summary>
	public Localizer Localizer { get; }

	// The adapter is the API of the suite: LanguageTag and LoadLanguage keep the callers off the Toolkit type, which TombIDE also uses for its own shell texts.

	/// <summary>
	/// The tag of the loaded language, such as <c>en</c>, or <see langword="null"/> before a language loads.
	/// </summary>
	public string? LanguageTag => Localizer.LanguageTag;

	/// <inheritdoc/>
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>
	/// The string of a key, or the last segment of the key when no loaded language holds it.
	/// </summary>
	/// <param name="key">The key, as <see cref="ResolveKey"/> takes it.</param>
	public string this[string key]
		=> Localizer[ResolveKey(key)];

	/// <summary>
	/// Loads a language with its parents and the English fallback.
	/// </summary>
	/// <param name="languageTag">The language tag, such as <c>en</c>; casing is ignored.</param>
	/// <returns><see langword="true"/> when the files hold the language or one of its parents; otherwise, <see langword="false"/>.</returns>
	public bool LoadLanguage(string languageTag)
		=> Localizer.LoadLanguage(languageTag);

	/// <summary>
	/// Gets the string of a key, telling a missing key from a found one.
	/// </summary>
	/// <param name="key">The key, as <see cref="ResolveKey"/> takes it.</param>
	/// <param name="value">The string when the key exists; otherwise, <see langword="null"/>.</param>
	/// <returns><see langword="true"/> when a loaded language holds the key; otherwise, <see langword="false"/>.</returns>
	public bool TryGet(string key, [NotNullWhen(true)] out string? value)
	{
		value = null;

		return !string.IsNullOrWhiteSpace(key) && Localizer.TryGetValue(ResolveKey(key), out value);
	}

	/// <summary>
	/// Makes a one-way binding to the string of a key, which refreshes when the language changes.
	/// </summary>
	/// <param name="key">The key, as <see cref="ResolveKey"/> takes it.</param>
	/// <returns>The binding.</returns>
	public Binding CreateBinding(string key)
		=> new($"[{ResolveKey(key)}]") { Mode = BindingMode.OneWay, Source = Localizer };

	/// <summary>
	/// Returns the absolute key that a lookup reads: a leading <c>~</c> is dropped, and when the key has three segments or more, the
	/// second one drops one of the suffixes <c>View</c>, <c>Window</c>, <c>Page</c> or <c>Dialog</c>.
	/// </summary>
	/// <param name="key">The key, absolute with or without a leading <c>~</c>.</param>
	/// <returns>The key to look up.</returns>
	public static string ResolveKey(string key)
	{
		string absoluteKey = key.TrimStart('~');
		string[] parts = absoluteKey.Split('.');

		if (parts.Length < 3)
			return absoluteKey;

		parts[1] = TrimComponentSuffix(parts[1]);

		return string.Join('.', parts);
	}

	/// <summary>
	/// Makes a localizer of the Toolkit over a folder that holds one folder per language, with the options of the suite.
	/// </summary>
	/// <param name="folder">The folder that holds the language folders.</param>
	/// <returns>The localizer, with its reports written to the log. No language is loaded.</returns>
	public static Localizer CreateLocalizer(string folder)
	{
		var localizer = new Localizer(new FolderLocalizationFileSource(folder), new LocalizerOptions { PreloadedFiles = PreloadedFiles });

		localizer.IssueReported += (_, e) => Log(e.Issue);

		return localizer;
	}

	/// <summary>
	/// The folder of the language files, beside TombLib.WPF.dll.
	/// </summary>
	/// <returns>The full path of the folder.</returns>
	public static string FindFolder()
		=> Path.Combine(Path.GetDirectoryName(typeof(AppLocalization).Assembly.Location) ?? string.Empty, "Resources", "Localization");

	/// <summary>
	/// Makes an adapter of its own over the language files beside TombLib.WPF.dll with the English texts loaded, for a text that is written the same on every machine,
	/// such as a generated reference. <see cref="Instance"/> follows the language of the user instead.
	/// </summary>
	/// <returns>The adapter.</returns>
	/// <exception cref="InvalidOperationException">The English files were not found.</exception>
	public static AppLocalization CreateEnglish()
	{
		string folder = FindFolder();
		Localizer localizer = CreateLocalizer(folder);

		if (!localizer.LoadLanguage("en"))
			throw new InvalidOperationException("The English texts were not found in " + folder + ".");

		return new AppLocalization(localizer);
	}

	// A missing key is a defect of the strings that the key check of the tests finds, and a view can ask for one on purpose (a command
	// tool tip without its own text), so it is a debug note; a missing language or an unreadable file is a warning with its exception.
	private static void Log(LocalizationIssue issue)
	{
		if (issue.Kind is LocalizationIssueKind.MissingKey)
			s_logger.Debug(issue.Message);
		else
			s_logger.Warn(issue.Exception, issue.Message);
	}

	private static string TrimComponentSuffix(string componentName)
	{
		foreach (string suffix in s_componentSuffixes)
		{
			if (componentName.Length > suffix.Length && componentName.EndsWith(suffix, StringComparison.Ordinal))
				return componentName[..^suffix.Length];
		}

		return componentName;
	}

	// The indexer and the language tag of this adapter change with those of the localizer; the adapter has no other property.
	private void OnLocalizerPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is not ("Item" or "Item[]" or nameof(LanguageTag)))
			return;

		PropertyChanged?.Invoke(this, e);
	}
}
