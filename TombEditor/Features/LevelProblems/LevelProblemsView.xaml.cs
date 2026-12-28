#nullable enable

using System.Windows.Controls;

namespace TombEditor.Features.LevelProblems;

/// <summary>The panel of the level problems.</summary>
public partial class LevelProblemsView : UserControl
{
	private LevelProblemsViewModel? _viewModel;

	/// <summary>Initializes a new instance of the <see cref="LevelProblemsView"/> class, which shows nothing before it is attached.</summary>
	public LevelProblemsView()
	{
		InitializeComponent();
	}

	/// <summary>Shows the problems of the open level from now on.</summary>
	/// <param name="viewModel">The view model, which the panel ends.</param>
	internal void Attach(LevelProblemsViewModel viewModel)
	{
		_viewModel = viewModel;
		DataContext = viewModel;
	}

	/// <summary>Ends the panel.</summary>
	public void Cleanup()
		=> _viewModel?.Cleanup();

	/// <summary>Gives the keyboard focus to the list of the problems, or to the button of the check while the list is empty.</summary>
	public void FocusList()
	{
		if (ProblemsGrid.HasItems)
			ProblemsGrid.Focus();
		else
			CheckButton.Focus();
	}
}
