using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Scripting;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// Builds and shows the Options window of the studio (plan phase 8): the generated pages of every declared setting, the pages of the colour themes and the keyboard shortcuts,
/// the live previews, and the rules of the switches that depend on each other.
/// </summary>
internal sealed class OptionsService(
	ISettingsRegistry registry,
	ISettings settings,
	IMessageBoxService messages,
	ILocalizationService localization,
	ScriptWorkspace workspace,
	EditorThemeService themes,
	AppThemeService appThemes,
	EditorPreviewFactory previews,
	WorkbenchKeyBindingsFactory keysFactory,
	StudioSettingsOptions options,
	ProjectScope scope,
	ILogger<OptionsService> logger,
	ILogger<KeyboardPageViewModel> keyboardLogger)
{
	private const string TrngProfile = "trng";

	/// <summary>
	/// Gets a value indicating whether the window is open now.
	/// </summary>
	public bool IsOpen { get; private set; }

	/// <summary>
	/// Makes the model of the window.
	/// </summary>
	/// <param name="keys">The key bindings, for the page of the shortcuts.</param>
	/// <returns>The model.</returns>
	public OptionsViewModel CreateModel(WorkbenchKeyBindings keys)
	{
		OptionsViewModel? model = null;

		ScriptEditorSettings Draft()
			=> model is null ? ScriptEditorSettings.Default : EditorSettings.Create(model.GetEffectiveValue);

		var themePage = new ThemeOptionsPage(appThemes, settings, localization, previews, Draft);

		model = new OptionsViewModel(
			registry,
			settings,
			localization,
			new OptionsViewModelOptions
			{
				Labels = CreateLabels(),
				ConfirmReset = title => messages.ConfirmAsync(localization.Format("~TombIDE.Options.ResetPageConfirm", title), localization["~TombIDE.Options.ResetPageCaption"], isRisky: true),
				PageOrder = PageOrderOf,
				IsPageAvailable = static page => !string.Equals(page, FindWidgetSettings.PageId, StringComparison.Ordinal),
				CustomPages = [themePage, new KeyboardOptionsPage(keys, localization, KeyboardClassicPreset.Create(keys), keyboardLogger)],
				GetAvailability = GetAvailability,
				CreatePagePreview = (pageId, owner) => CreatePreview(pageId, owner)
			},
			logger);

		return model;
	}

	/// <summary>
	/// Shows the window and waits until it is closed.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait for the key bindings.</param>
	/// <returns>A task that completes when the window closed.</returns>
	public async Task ShowAsync(CancellationToken cancellationToken)
	{
		if (IsOpen)
			return;

		WorkbenchKeyBindings keys = await keysFactory.GetAsync(cancellationToken).ConfigureAwait(true);
		OptionsViewModel model = CreateModel(keys);

		IsOpen = true;

		try
		{
			var window = new OptionsWindow(model, ReadSize(), WriteSize);

			if (!DialogOwner.Attach(window))
				window.WindowStartupLocation = WindowStartupLocation.CenterScreen;

			_ = window.ShowDialog();
		}
		finally
		{
			IsOpen = false;
			model.Dispose();
		}
	}

	private static int PageOrderOf(string page)
		=> page switch
		{
			"Editor" => 10,
			"Documents" => 30,
			"Workbench" => 40,
			"IrisScript" => 60,
			"GameFlow" => 61,
			"Lua" => 62,
			"TRX" => 63,
			_ => 50
		};

	// A language page is shown for a language that the workspace binds (a module registers its settings only then); the rules below are the ones of the temporary compiler switch.
	private OptionAvailability GetAvailability(SettingDescriptor descriptor, Func<SettingDescriptor, object?> read)
	{
		if (string.Equals(descriptor.Id, StudioSettings.EditorTheme.Id, StringComparison.Ordinal))
			return new OptionAvailability { IsApplicable = false };

		if (string.Equals(descriptor.Id, IrisScriptSettings.UseNgCenter.Id, StringComparison.Ordinal))
			return new OptionAvailability { IsApplicable = string.Equals(workspace.Profile.Id.Value, TrngProfile, StringComparison.Ordinal) };

		// The options of the minimap only act while the minimap is drawn, which needs the scroll map.
		if (descriptor.Id.StartsWith("editor.minimap.", StringComparison.Ordinal))
		{
			return read(EditorSettings.Minimap) is true && read(EditorSettings.OverviewRuler) is true
				? OptionAvailability.Available
				: new OptionAvailability { IsEnabled = false, Note = localization["~TombIDE.Settings.Note.NeedsMinimap"] };
		}

		bool oldCompiler = string.Equals(workspace.Profile.Id.Value, TrngProfile, StringComparison.Ordinal) && read(IrisScriptSettings.UseNgCenter) is true;

		if (string.Equals(descriptor.Id, IrisScriptSettings.BuildOnSave.Id, StringComparison.Ordinal))
			return oldCompiler ? new OptionAvailability { IsEnabled = false, Note = localization["~TombIDE.Settings.Note.NotWithOldCompiler"] } : OptionAvailability.Available;

		if (string.Equals(descriptor.Id, IrisScriptSettings.UseNewIncludeMethod.Id, StringComparison.Ordinal))
		{
			return !string.Equals(workspace.Profile.Id.Value, TrngProfile, StringComparison.Ordinal)
				? new OptionAvailability { IsApplicable = false }
				: oldCompiler ? OptionAvailability.Available : new OptionAvailability { IsEnabled = false, Note = localization["~TombIDE.Settings.Note.OnlyWithOldCompiler"] };
		}

		return OptionAvailability.Available;
	}

	// The pages of the editor and of each language show the real editor host with a short script, following the settings that the window holds and has not applied.
	private System.Windows.FrameworkElement? CreatePreview(string pageId, OptionsViewModel owner)
	{
		IReadOnlyList<TombLib.Scripting.Languages.IScriptLanguage> languages = pageId == "Editor"
			? previews.Languages
			: [.. previews.Languages.Where(language => string.Equals(language.Id.Value, pageId, StringComparison.OrdinalIgnoreCase))];

		if (languages.Count == 0)
			return null;

		return new SettingsPreview(previews, languages, owner, themes.CodeTheme);
	}

	private OptionsLabels CreateLabels()
		=> new()
		{
			Title = localization["~TombIDE.Options.Title"],
			SearchHint = localization["~TombIDE.Options.SearchHint"],
			ClearSearch = localization["~TombIDE.Search.Clear"],
			NoResults = localization["~TombIDE.Options.NoResults"],
			UserScope = localization["~TombIDE.Options.UserScope"],
			ProjectScope = localization["~TombIDE.Options.ProjectScope"],
			ScopeTip = localization["~TombIDE.Options.ScopeTip"],
			DefaultFormat = localization["~TombIDE.Options.DefaultFormat"],
			InheritedFormat = localization["~TombIDE.Options.InheritedFormat"],
			OverriddenFormat = localization["~TombIDE.Options.OverriddenFormat"],
			ModifiedTip = localization["~TombIDE.Options.ModifiedTip"],
			ResetTip = localization["~TombIDE.Options.ResetTip"],
			ResetPage = localization["~TombIDE.Options.ResetPage"],
			Apply = localization["~Common.Apply"],
			Ok = localization["~Common.OK"],
			Cancel = localization["~Common.Cancel"],
			On = localization["~TombIDE.Options.On"],
			Off = localization["~TombIDE.Options.Off"],
			SaveFailedFormat = localization["~TombIDE.Options.SaveFailedFormat"]
		};

	private string WindowFile => Path.Combine(Path.GetDirectoryName(options.UserSettingsFile) ?? string.Empty, "ScriptingStudioOptionsWindow.json");

	private Size? ReadSize()
	{
		try
		{
			using FileStream stream = File.OpenRead(WindowFile);
			using JsonDocument document = JsonDocument.Parse(stream);

			return new Size(document.RootElement.GetProperty("width").GetDouble(), document.RootElement.GetProperty("height").GetDouble());
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException)
		{
			// No saved size, or a file that was edited by hand and cannot be read: the window opens at its default size.
			return null;
		}
	}

	private void WriteSize(Size size)
	{
		try
		{
			_ = Directory.CreateDirectory(Path.GetDirectoryName(WindowFile) ?? string.Empty);
			File.WriteAllText(WindowFile, JsonSerializer.Serialize(new { width = Math.Round(size.Width), height = Math.Round(size.Height) }));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			logger.LogWarning(exception, "The size of the Options window could not be saved.");
		}
	}
}
