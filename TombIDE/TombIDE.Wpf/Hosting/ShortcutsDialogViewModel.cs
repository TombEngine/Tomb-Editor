using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Shortcuts;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The dialog of Help > Keyboard Shortcuts (F47): the shortcut table in the frame of the dialog service. OK writes the staged keys and closes; Cancel drops them. A key that a file refuses keeps the
/// dialog open with the reason under the recording box.
/// </summary>
public sealed class ShortcutsDialogViewModel : DialogViewModelBase<bool>, IDialogViewModel
{
	private readonly IAsyncRelayCommand _accept;

	/// <summary>
	/// Initializes a new instance of the <see cref="ShortcutsDialogViewModel"/> class.
	/// </summary>
	/// <param name="table">The shortcut table.</param>
	/// <param name="text">The texts.</param>
	public ShortcutsDialogViewModel(ShortcutTableViewModel table, Localizer text)
		: base(dismissedResult: false)
	{
		Table = table;
		Title = text["TombIDE.Shell.Shortcuts.Title"];
		AcceptText = text["TombIDE.Shell.Shortcuts.Accept"];
		CancelText = text["TombIDE.Shell.Shortcuts.Cancel"];

		_accept = new AsyncRelayCommand(ApplyAsync, () => CanAccept);
	}

	/// <summary>
	/// Gets the shortcut table.
	/// </summary>
	public ShortcutTableViewModel Table { get; }

	/// <summary>
	/// Gets the command of OK, which writes the keys before the dialog closes.
	/// </summary>
	ICommand? IDialogViewModel.AcceptCommand => _accept;

	/// <inheritdoc/>
	protected override bool GetAcceptedResult()
		=> true;

	/// <inheritdoc/>
	protected override void OnClosedCore()
		=> Table.Cancel();

	private async Task ApplyAsync()
	{
		string? problem;

		using (BeginBusy())
			problem = await Table.ApplyAsync(BusyCancellationToken);

		if (problem is not null)
		{
			Table.Note = problem;

			return;
		}

		Accept();
	}
}
