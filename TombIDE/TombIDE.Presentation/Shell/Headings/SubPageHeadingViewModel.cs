using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TombIDE.Presentation.Localization;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Presentation.Shell.Headings;

/// <summary>
/// The heading of a sub-page of a mode (design R8, R9, R10: "Level Manager &gt; New Level", Publish, Update Engine): the Back button, the breadcrumb that ends in the title of the page, and the
/// muted line under the title (the step, or what was detected). The Back button is the Back of the title bar and of the keyboard (Alt+Left), so it goes back in the history of the project; it is
/// disabled while an operation of the page runs (only Cancel stays live, design M02).
/// </summary>
public sealed class SubPageHeadingViewModel : ObservableObject
{
	private readonly ProjectSessionViewModel _session;
	private readonly ILocalizer _text;
	private readonly IShortcutTexts _shortcuts;

	private string _detail = string.Empty;
	private bool _isBusy;

	/// <summary>
	/// Creates the heading.
	/// </summary>
	/// <param name="session">The project whose history Back goes back in.</param>
	/// <param name="text">The texts.</param>
	/// <param name="shortcuts">The shortcut that the tooltip of Back names.</param>
	/// <param name="crumbs">The titles of the breadcrumb, from the mode to the page; the last one is the title of the page.</param>
	public SubPageHeadingViewModel(ProjectSessionViewModel session, ILocalizer text, IShortcutTexts shortcuts, IReadOnlyList<string> crumbs)
	{
		_session = session;
		_text = text;
		_shortcuts = shortcuts;

		Crumbs = crumbs;
		BackCommand = new RelayCommand(() => _ = _session.GoBack(), () => !_isBusy && _session.Navigation.CanGoBack);

		session.Navigation.Changed += (_, _) => BackCommand.NotifyCanExecuteChanged();
	}

	/// <summary>Gets the titles of the breadcrumb, the mode first.</summary>
	public IReadOnlyList<string> Crumbs { get; }

	/// <summary>Gets the title of the page: the last crumb.</summary>
	public string Title => Crumbs.Count > 0 ? Crumbs[^1] : string.Empty;

	/// <summary>Gets the crumbs that lead to the page, without the page itself.</summary>
	public IReadOnlyList<string> Parents => [.. Crumbs.Take(Crumbs.Count - 1)];

	/// <summary>Gets or sets the muted line under the title: the step of a form, or what was detected.</summary>
	public string Detail
	{
		get => _detail;
		set
		{
			if (SetProperty(ref _detail, value))
				OnPropertyChanged(nameof(HasDetail));
		}
	}

	/// <summary>Gets a value indicating whether the heading has a muted line.</summary>
	public bool HasDetail => _detail.Length > 0;

	/// <summary>Gets or sets a value indicating whether an operation of the page runs, which disables Back.</summary>
	public bool IsBusy
	{
		get => _isBusy;
		set
		{
			if (!SetProperty(ref _isBusy, value))
				return;

			BackCommand.NotifyCanExecuteChanged();
		}
	}

	/// <summary>Gets the tooltip of Back: "Back (Alt+Left)".</summary>
	public string BackTooltip => _text.Format("Shell.TitleBar.Back", _shortcuts.Get(ShellCommandIds.NavigateBack));

	/// <summary>Goes back in the history of the project; the same action as the Back of the title bar.</summary>
	public IRelayCommand BackCommand { get; }
}
