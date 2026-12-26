using System.Windows.Controls.Primitives;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// A <see cref="ToggleButton"/> whose check state belongs to its binding: a click or a toggle through UI Automation runs <see cref="ButtonBase.Command"/>
/// and never flips <see cref="ToggleButton.IsChecked"/> itself, so a one-way binding to a view model is never overridden by a local state that the view model does not know.
/// </summary>
/// <remarks>
/// Use it for a selection that the command decides, such as the tile of the mode that is shown: the command changes the view model, and the binding brings the new state back.
/// Style it with any <see cref="ToggleButton"/> style, such as <c>ToolBar.ToggleButtonStyleKey</c>.
/// </remarks>
public class BoundToggleButton : ToggleButton
{
	private bool _isClicking;

	/// <inheritdoc/>
	protected override void OnClick()
	{
		_isClicking = true;

		try
		{
			base.OnClick();
		}
		finally
		{
			_isClicking = false;
		}
	}

	/// <summary>
	/// Runs the command instead of changing the check state. A click reaches here first and runs the command right after, so only a toggle that does not come from a click (UI
	/// Automation, a screen reader) runs it here.
	/// </summary>
	protected override void OnToggle()
	{
		if (_isClicking || Command is not { } command)
			return;

		if (command.CanExecute(CommandParameter))
			command.Execute(CommandParameter);
	}
}
