using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using TombLib.Workbench.Wpf.Extensions;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// The dialog of Help > Extensions: the page that the options of the other programs have, in the frame of the dialog service. OK stores the switches and the options and closes; Cancel drops
/// them. When they cannot be stored the dialog stays open and says why.
/// </summary>
public sealed class ExtensionsDialogViewModel : DialogViewModelBase<bool>, IDialogViewModel
{
	private readonly TombIdeExtensionSettings _settings;
	private readonly Localizer _text;
	private readonly IAsyncRelayCommand _accept;

	/// <summary>
	/// Initializes a new instance of the <see cref="ExtensionsDialogViewModel"/> class.
	/// </summary>
	/// <param name="page">The page of the extensions.</param>
	/// <param name="settings">Keeps what the user chooses.</param>
	/// <param name="text">The texts.</param>
	public ExtensionsDialogViewModel(ExtensionsViewModel page, TombIdeExtensionSettings settings, Localizer text)
		: base(dismissedResult: false)
	{
		_settings = settings;
		_text = text;

		Page = page;
		Page.Options.Show(settings.Options);

		Title = text["TombIDE.Shell.Extensions.Title"];
		AcceptText = text["TombIDE.Shell.Extensions.Accept"];
		CancelText = text["TombIDE.Shell.Extensions.Cancel"];

		_accept = new AsyncRelayCommand(ApplyAsync, () => CanAccept);
	}

	/// <summary>Gets the page of the extensions.</summary>
	public ExtensionsViewModel Page { get; }

	/// <summary>Gets why the choices could not be stored, or an empty text.</summary>
	public string Problem { get; private set; } = string.Empty;

	/// <summary>Gets a value indicating whether <see cref="Problem"/> has something to say.</summary>
	public bool HasProblem => Problem.Length > 0;

	/// <summary>Gets the command of OK, which stores the choices before the dialog closes.</summary>
	ICommand? IDialogViewModel.AcceptCommand => _accept;

	/// <inheritdoc/>
	protected override bool GetAcceptedResult()
		=> true;

	private async Task ApplyAsync()
	{
		try
		{
			using (BeginBusy())
				await _settings.StoreAsync(Page);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			Problem = _text.Format("TombIDE.Shell.Extensions.SaveFailed", exception.Message);

			RaisePropertyChanged(nameof(Problem));
			RaisePropertyChanged(nameof(HasProblem));

			return;
		}

		Accept();
	}
}
