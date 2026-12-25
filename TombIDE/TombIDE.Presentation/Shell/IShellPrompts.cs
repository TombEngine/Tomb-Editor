using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The questions and announcements that the shell makes to the user outside of a dialog of its own: a project that cannot be opened, a project that was converted. The WPF layer
/// shows them with the message box of the Toolkit; a test records them.
/// </summary>
public interface IShellPrompts
{
	/// <summary>
	/// Tells the user that something did not work.
	/// </summary>
	/// <param name="title">The title of the box.</param>
	/// <param name="message">What happened and what the user can do about it.</param>
	/// <returns>A task that is complete when the user closed the box.</returns>
	Task ShowErrorAsync(string title, string message);

	/// <summary>
	/// Tells the user something that needs no answer.
	/// </summary>
	/// <param name="title">The title of the box.</param>
	/// <param name="message">What happened.</param>
	/// <returns>A task that is complete when the user closed the box.</returns>
	Task ShowInformationAsync(string title, string message);

	/// <summary>
	/// Asks the user to confirm something that cannot be undone from the page that asked (a level that goes into the recycle bin). The box has two buttons, and the one that cancels is
	/// the default, so that Enter never confirms.
	/// </summary>
	/// <param name="title">The title of the box.</param>
	/// <param name="message">What will happen.</param>
	/// <param name="confirmText">The text of the button that does it.</param>
	/// <param name="cancelText">The text of the button that does not.</param>
	/// <returns><see langword="true"/> when the user confirmed; closing the box is <see langword="false"/>.</returns>
	Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText);

	/// <summary>
	/// Asks the user to choose between two things that cannot be undone. The box has three buttons, and the one that does neither is the default and the answer of Escape and of the X, so that nothing
	/// is lost without a choice.
	/// </summary>
	/// <param name="title">The title of the box.</param>
	/// <param name="message">What the choice is about.</param>
	/// <param name="firstText">The text of the button of the first choice.</param>
	/// <param name="secondText">The text of the button of the second choice.</param>
	/// <param name="cancelText">The text of the button that does neither.</param>
	/// <returns><see langword="true"/> for the first choice and <see langword="false"/> for the second; <see langword="null"/> when the user chose neither or closed the box.</returns>
	Task<bool?> ChooseAsync(string title, string message, string firstText, string secondText, string cancelText);

	/// <summary>
	/// Shows the About window that the editors share, with the banner of TombIDE, and waits until the user closes it.
	/// </summary>
	void ShowAbout();
}
