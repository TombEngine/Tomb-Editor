using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Input;

namespace TombIDE.Presentation.EngineUpdate;

/// <summary>
/// A notice of the Level Manager about the engine of the project (design V09, [LEVEL-BANNER]): an outdated engine with the button that opens Update Engine, an engine that is newer than this
/// TombIDE, or the note that the project has a legacy structure. It sits under the heading in the notice frame of the other notices.
/// </summary>
public sealed class EngineNoticeViewModel : ObservableObject
{
	private bool _isActionEnabled;

	/// <summary>
	/// Creates the notice.
	/// </summary>
	/// <param name="isWarning">Whether the notice is a warning, as opposed to information.</param>
	/// <param name="text">The sentence.</param>
	/// <param name="actionText">The text of the button, or an empty text for a notice without one.</param>
	/// <param name="action">What the button does, or <see langword="null"/>.</param>
	/// <param name="isActionEnabled">Whether the button can be used now (an update that is blocked keeps its button disabled).</param>
	/// <param name="linkText">The text of the link after the sentence, or an empty text.</param>
	/// <param name="link">What the link does, or <see langword="null"/>.</param>
	public EngineNoticeViewModel(bool isWarning, string text, string actionText = "", ICommand? action = null, bool isActionEnabled = true, string linkText = "", ICommand? link = null)
	{
		IsWarning = isWarning;
		Text = text;
		ActionText = actionText;
		ActionCommand = action;
		LinkText = linkText;
		LinkCommand = link;
		_isActionEnabled = isActionEnabled;
	}

	/// <summary>Gets a value indicating whether the notice is a warning (the warning icon); otherwise it is information.</summary>
	public bool IsWarning { get; }

	/// <summary>Gets the key of the icon of the notice.</summary>
	public string IconKey => IsWarning ? "Misc/DarkUI/warning" : "Misc/DarkUI/info";

	/// <summary>Gets the sentence.</summary>
	public string Text { get; }

	/// <summary>Gets the text of the button.</summary>
	public string ActionText { get; }

	/// <summary>Gets a value indicating whether the notice has a button.</summary>
	public bool HasAction => ActionText.Length > 0 && ActionCommand is not null;

	/// <summary>Gets what the button does.</summary>
	public ICommand? ActionCommand { get; }

	/// <summary>Gets a value indicating whether the button can be used now.</summary>
	public bool IsActionEnabled => _isActionEnabled;

	/// <summary>Gets the text of the link.</summary>
	public string LinkText { get; }

	/// <summary>Gets a value indicating whether the notice has a link.</summary>
	public bool HasLink => LinkText.Length > 0 && LinkCommand is not null;

	/// <summary>Gets what the link does.</summary>
	public ICommand? LinkCommand { get; }
}
