using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using TombIDE.Core.CodeEditors;
using TombIDE.Core.Processes;
using TombIDE.Core.Settings;

namespace TombIDE.Presentation.Shell.CodeEditors;

/// <summary>
/// Opens the script folder of a project in Visual Studio Code ([SHELL-VSCODE]): finds the program (the verified path that was saved, <c>code</c> on the path, the places of the installer),
/// offers what to do when there is none (the download page, browsing for <c>Code.exe</c>, cancel), saves the verified path, and asks once whether to install the Lua extension, with a
/// "Don't ask again" answer that is saved too.
/// </summary>
public sealed class CodeEditorWorkflow
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IVsCodeLocator _locator;
	private readonly IIdeSettingsStore _settings;
	private readonly IShellQuestions _questions;
	private readonly IShellPrompts _prompts;
	private readonly IDialogService _dialogs;
	private readonly IProgramStarter _starter;
	private readonly Localizer _text;

	/// <summary>
	/// Creates the workflow.
	/// </summary>
	/// <param name="locator">Finds and starts Visual Studio Code.</param>
	/// <param name="settings">Keeps the verified path and the answer about the extension.</param>
	/// <param name="questions">Asks the questions with their own answers.</param>
	/// <param name="prompts">Tells the user what went wrong.</param>
	/// <param name="dialogs">Shows the picker for <c>Code.exe</c>.</param>
	/// <param name="starter">Opens the download page.</param>
	/// <param name="text">The texts.</param>
	public CodeEditorWorkflow(
		IVsCodeLocator locator,
		IIdeSettingsStore settings,
		IShellQuestions questions,
		IShellPrompts prompts,
		IDialogService dialogs,
		IProgramStarter starter,
		Localizer text)
	{
		_locator = locator;
		_settings = settings;
		_questions = questions;
		_prompts = prompts;
		_dialogs = dialogs;
		_starter = starter;
		_text = text;
	}

	/// <summary>
	/// Opens a folder in Visual Studio Code.
	/// </summary>
	/// <param name="owner">The window that the dialogs belong to.</param>
	/// <param name="folder">The folder (the script folder of the project).</param>
	/// <returns><see langword="true"/> when the folder was handed to Visual Studio Code; <see langword="false"/> when the user canceled or there is no Visual Studio Code.</returns>
	public async Task<bool> OpenFolderAsync(INotifyPropertyChanged owner, string folder)
	{
		IdeSettings settings = await _settings.LoadAsync();
		string? codePath = await ResolveAsync(settings) ?? await AskForCodeAsync(owner);

		if (codePath is null)
			return false;

		if (!string.Equals(codePath, settings.VsCodePath, StringComparison.Ordinal))
			settings = await TryUpdateSettingsAsync(current => current with { VsCodePath = codePath }) ?? settings;

		if (!settings.DoNotAskToInstallLuaExtension)
			await OfferLuaExtensionAsync(codePath);

		try
		{
			_locator.OpenFolder(codePath, folder);

			return true;
		}
		catch (Exception exception) when (exception is IOException or Win32Exception or InvalidOperationException)
		{
			s_logger.Warn(exception, "Visual Studio Code could not open {0}.", folder);

			await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.VsCode.OpenFailed", folder, exception.Message));

			return false;
		}
	}

	private async Task<string?> ResolveAsync(IdeSettings settings)
	{
		if (settings.VsCodePath is { Length: > 0 } saved && (saved == VsCodeLocator.PathName || File.Exists(saved)) && await _locator.VerifyAsync(saved))
			return saved;

		return await _locator.FindAsync();
	}

	private async Task<string?> AskForCodeAsync(INotifyPropertyChanged owner)
	{
		switch (await _questions.AskVsCodeMissingAsync())
		{
			case VsCodeMissingChoice.Download:
				OpenDownloadPage();

				return null;

			case VsCodeMissingChoice.Browse:
				return await BrowseAsync(owner);

			default:
				return null;
		}
	}

	private async Task<string?> BrowseAsync(INotifyPropertyChanged owner)
	{
		PickerResult picked = await _dialogs.PickOpenFilesAsync(
			owner,
			OpenFilePickerOptions.Default with
			{
				Title = _text["TombIDE.Shell.VsCode.Browse.Title"],
				InitialFolderPath = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
				Filters = [new FilePickerFilter(_text["TombIDE.Shell.VsCode.Browse.Filter"], ["*.exe"])]
			});

		if (picked.FirstPath is not { } codeExe)
			return null;

		string? startFile = await _locator.FromCodeExecutableAsync(codeExe);

		if (startFile is null)
			await _prompts.ShowErrorAsync(_text["TombIDE.Shell.VsCode.Invalid.Title"], _text["TombIDE.Shell.VsCode.Invalid.Text"]);

		return startFile;
	}

	private async Task OfferLuaExtensionAsync(string codePath)
	{
		if (await _locator.IsLuaExtensionInstalledAsync(codePath))
			return;

		LuaExtensionChoice choice = await _questions.AskInstallLuaExtensionAsync();

		if (choice == LuaExtensionChoice.Install)
			_locator.InstallLuaExtension(codePath);

		if (choice != LuaExtensionChoice.NotNow)
			_ = await TryUpdateSettingsAsync(current => current with { DoNotAskToInstallLuaExtension = true });
	}

	// The settings only spare a question next time: a file that cannot be written is logged, and the folder still opens.
	private async Task<IdeSettings?> TryUpdateSettingsAsync(Func<IdeSettings, IdeSettings> change)
	{
		try
		{
			return await _settings.UpdateAsync(change);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The settings of the code editor could not be saved.");

			return null;
		}
	}

	private void OpenDownloadPage()
	{
		try
		{
			_starter.OpenAddress(ShellLinks.VisualStudioCode);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The download page of Visual Studio Code could not be opened.");
		}
	}
}
