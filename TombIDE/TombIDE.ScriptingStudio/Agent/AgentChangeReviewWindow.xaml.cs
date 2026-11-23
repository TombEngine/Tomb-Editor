using System;
using System.Windows;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The window of the review of a change that an agent proposes.
/// </summary>
internal sealed partial class AgentChangeReviewWindow : Window
{
	private readonly AgentChangeModel _model;

	/// <summary>
	/// Initializes a new instance of the <see cref="AgentChangeReviewWindow"/> class.
	/// </summary>
	/// <param name="model">The change.</param>
	/// <param name="title">The title of the window.</param>
	public AgentChangeReviewWindow(AgentChangeModel model, string title)
	{
		_model = model;

		InitializeComponent();

		Title = title;
		DataContext = model;

		// An agent that gave no description leaves no label either.
		if (string.IsNullOrEmpty(model.Description))
			DescriptionPanel.Visibility = Visibility.Collapsed;

		model.Decided += HandleDecided;
		Closed += (_, _) => model.Decided -= HandleDecided;
	}

	/// <summary>
	/// Gets a value indicating whether the user chose to apply the accepted hunks. A window that closes any other way is a rejection.
	/// </summary>
	public bool IsApplied { get; private set; }

	private void HandleDecided(object? sender, bool apply)
	{
		IsApplied = apply && _model.AcceptedCount > 0;
		Close();
	}
}
