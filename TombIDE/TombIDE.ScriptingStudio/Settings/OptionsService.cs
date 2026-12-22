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
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Shortcuts;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Scripting;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Theming.Wpf;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF;
using TombLib.WPF.Controls.FileTypes;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// Builds and shows the Options window of the studio: the generated pages of every declared setting, the pages of the color themes and the keyboard shortcuts,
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
	ILogger<ShortcutTableViewModel> keyboardLogger,
	IShortcutSourceProvider? hostShortcuts = null,
	IStartupPreferences? startup = null,
	IFileTypesService? fileTypes = null,
	AgentToolController? agents = null,
	AgentBridgeUserRequest? agentRequest = null,
	HostAgentTools? hostAgents = null)
{
	// NG Center replaces the IrisScript build of NG_Scripter.NET (the builder factory maps the one to the other), so its options apply to a profile that builds with it.
	private bool BuildsWithNgScripter
		=> workspace.Profile.Builders.Any(static builder => builder.BuilderId == IrisScriptIds.NgScripterBuilder);

	/// <summary>
	/// Gets a value indicating whether the window is open now.
	/// </summary>
	public bool IsOpen { get; private set; }

	/// <summary>
	/// Makes the model of the window, with the shortcut table of the host (the shell of TombIDE) on the page of the shortcuts when the host gives one.
	/// </summary>
	/// <param name="keys">The key bindings of the studio.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the key bindings of the host.</param>
	/// <returns>The model.</returns>
	public async Task<OptionsViewModel> CreateModelAsync(WorkbenchKeyBindings keys, CancellationToken cancellationToken)
	{
		IReadOnlyList<IShortcutSource>? shortcuts = hostShortcuts is null ? null : await hostShortcuts.GetSourcesAsync(cancellationToken).ConfigureAwait(true);

		return CreateModel(keys, shortcuts);
	}

	/// <summary>
	/// Makes the model of the window.
	/// </summary>
	/// <param name="keys">The key bindings of the studio, for the page of the shortcuts.</param>
	/// <param name="shortcuts">The sources of the shortcut table that the host gives, or <see langword="null"/> for the keys of this studio alone.</param>
	/// <returns>The model.</returns>
	public OptionsViewModel CreateModel(WorkbenchKeyBindings keys, IReadOnlyList<IShortcutSource>? shortcuts = null)
	{
		IReadOnlyList<IShortcutSource> sources = shortcuts ?? [StudioShortcutCommands.CreateSource(keys, localization)];
		var themePage = new ThemeOptionsPage(appThemes, localization, previews);

		var model = new OptionsViewModel(
			registry,
			settings,
			localization,
			new OptionsViewModelOptions
			{
				Labels = CreateLabels(),
				ConfirmReset = title => messages.ConfirmAsync(DescribeReset(title), localization["~TombIDE.Options.ResetPageCaption"], isRisky: true),
				PageOrder = PageOrderOf,
				IsPageAvailable = static page => !string.Equals(page, FindWidgetSettings.PageId, StringComparison.Ordinal),
				CustomPages = CreateCustomPages(themePage, sources),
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
	/// <param name="pageId">The page that the window opens on, or <see langword="null"/> for the first.</param>
	/// <returns>A task that completes when the window closed.</returns>
	public async Task ShowAsync(CancellationToken cancellationToken, string? pageId = null)
	{
		if (IsOpen)
			return;

		WorkbenchKeyBindings keys = await keysFactory.GetAsync(cancellationToken).ConfigureAwait(true);
		OptionsViewModel model = await CreateModelAsync(keys, cancellationToken).ConfigureAwait(true);

		if (pageId is not null && model.Pages.FirstOrDefault(page => string.Equals(page.Id, pageId, StringComparison.Ordinal)) is { } page)
			model.SelectedPage = page;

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

	// The keyboard page of a studio in TombIDE holds the keys of the shell too, and its reset puts those back as well.
	private string DescribeReset(string title)
	{
		if (hostShortcuts is not null && string.Equals(title, localization["~TombIDE.Settings.Page.Keyboard"], StringComparison.Ordinal))
			return localization["~TombIDE.Options.ResetKeysConfirm"];

		return localization.Format("~TombIDE.Options.ResetPageConfirm", title);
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

	// A language page is shown for a language that the workspace binds (a module registers its settings only then); the rules below are the ones of the compiler switch.
	private OptionAvailability GetAvailability(SettingDescriptor descriptor, Func<SettingDescriptor, object?> read)
	{
		if (string.Equals(descriptor.Id, IrisScriptSettings.UseNgCenter.Id, StringComparison.Ordinal))
			return new OptionAvailability { IsApplicable = BuildsWithNgScripter };

		// The options of the minimap only act while the minimap is drawn, which needs the scroll map.
		if (descriptor.Id.StartsWith("editor.minimap.", StringComparison.Ordinal))
		{
			return read(EditorSettings.Minimap) is true && read(EditorSettings.OverviewRuler) is true
				? OptionAvailability.Available
				: new OptionAvailability { IsEnabled = false, Note = localization["~TombIDE.Settings.Note.NeedsMinimap"] };
		}

		bool oldCompiler = BuildsWithNgScripter && read(IrisScriptSettings.UseNgCenter) is true;

		if (string.Equals(descriptor.Id, IrisScriptSettings.BuildOnSave.Id, StringComparison.Ordinal))
			return oldCompiler ? new OptionAvailability { IsEnabled = false, Note = localization["~TombIDE.Settings.Note.NotWithOldCompiler"] } : OptionAvailability.Available;

		if (string.Equals(descriptor.Id, IrisScriptSettings.UseNewIncludeMethod.Id, StringComparison.Ordinal))
		{
			return !BuildsWithNgScripter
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

	// The pages "Startup" and "File types" are the shell's: a studio that stands alone has no shell, so it has neither. The page "AI agents" is there whenever the studio has the agent bridge.
	private IOptionsCustomPage[] CreateCustomPages(ThemeOptionsPage themePage, IReadOnlyList<IShortcutSource> sources)
	{
		var keyboardPage = new KeyboardOptionsPage(sources, localization, KeyboardClassicPreset.Keys, keyboardLogger);
		List<IOptionsCustomPage> pages = [themePage, keyboardPage];

		if (startup is not null)
			pages.Add(new StartupOptionsPage(startup, localization));

		if (fileTypes is not null)
			pages.Add(new FileTypesOptionsPage(fileTypes, localization));

		if (agents is not null && agentRequest is not null)
			pages.Add(new AgentsOptionsPage(agents, agentRequest, localization, hostAgents ?? HostAgentTools.None));

		return [.. pages];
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
