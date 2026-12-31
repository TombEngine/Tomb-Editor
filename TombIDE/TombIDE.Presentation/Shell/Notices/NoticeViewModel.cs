using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Notices;

/// <summary>
/// The one notice of the application: a severity with its icon, an optional title, the message, buttons that sit beside the text (under it when they do not fit), the
/// problems that a picture or an icon has with a fix for each, and the buttons of the footer that commit or cancel. The view is one data template over the <c>InfoBar</c> of DarkUI. The
/// notices of a project (that its file was converted, that its engine can be updated) derive from it, and a page that has a problem to tell makes one.
/// </summary>
public class NoticeViewModel : ObservableObject
{
	private readonly string? _iconKey;
	private bool _isDismissed;

	/// <summary>
	/// Creates the notice.
	/// </summary>
	/// <param name="severity">How much the notice matters.</param>
	/// <param name="message">The text of the notice.</param>
	public NoticeViewModel(NoticeSeverity severity, string message)
	{
		Severity = severity;
		Message = message;
		DismissCommand = new RelayCommand(() => IsDismissed = true);
	}

	/// <summary>Gets how much the notice matters.</summary>
	public NoticeSeverity Severity { get; }

	/// <summary>Gets the key of the icon of the notice: the one that was given, or the one of the severity.</summary>
	public string IconKey
	{
		get => _iconKey ?? NoticeSeverities.GetIconKey(Severity);
		init => _iconKey = value;
	}

	/// <summary>Gets the first line, in semibold, or an empty text for a notice without one.</summary>
	public string Title { get; init; } = string.Empty;

	/// <summary>Gets a value indicating whether the notice has a title.</summary>
	public bool HasTitle => Title.Length > 0;

	/// <summary>Gets the text of the notice.</summary>
	public string Message { get; }

	/// <summary>Gets the buttons beside the text.</summary>
	public IReadOnlyList<NoticeAction> Actions { get; init; } = [];

	/// <summary>Gets a link under the text, a flat button (the engine notice's "Learn more"), or <see langword="null"/>.</summary>
	public NoticeAction? Link { get; init; }

	/// <summary>Gets a value indicating whether the notice has anything under its text: a link, or problems.</summary>
	public bool HasContent => Link is not null || HasProblems;

	/// <summary>Gets the problems that the notice lists, each with its own fix.</summary>
	public IReadOnlyList<NoticeProblem> Problems { get; init; } = [];

	/// <summary>Gets a value indicating whether the notice lists problems.</summary>
	public bool HasProblems => Problems.Count > 0;

	/// <summary>Gets the buttons of the footer, which cancel the notice or commit what it offers ("Cancel", "Fix Both and Use").</summary>
	public IReadOnlyList<NoticeAction> FooterActions { get; init; } = [];

	/// <summary>Gets a value indicating whether the notice has a footer.</summary>
	public bool HasFooter => FooterActions.Count > 0;

	/// <summary>Gets a value indicating whether the notice has a close button: the notice is gone when it is used and does not come back for the session.</summary>
	public bool IsClosable { get; init; }

	/// <summary>Gets the id that UI Automation and the tests find the notice by, or an empty text.</summary>
	public string AutomationId { get; init; } = string.Empty;

	/// <summary>Gets a value indicating whether the user dismissed the notice; the view hides it then.</summary>
	public bool IsDismissed
	{
		get => _isDismissed;
		protected set => SetProperty(ref _isDismissed, value);
	}

	/// <summary>Dismisses the notice for this session.</summary>
	public ICommand DismissCommand { get; }
}
