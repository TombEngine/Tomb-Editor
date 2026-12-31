using System;
using System.Windows;

namespace TombIDE.ScriptingStudio.Features.ChangeReview;

/// <summary>
/// The window of the review of a proposed change.
/// </summary>
internal sealed partial class ChangeReviewWindow : Window
{
	private readonly ChangeReviewModel _model;

	/// <summary>
	/// Initializes a new instance of the <see cref="ChangeReviewWindow"/> class.
	/// </summary>
	/// <param name="model">The change.</param>
	public ChangeReviewWindow(ChangeReviewModel model)
	{
		_model = model;

		InitializeComponent();

		DataContext = model;

		// A change without a description has no label either.
		if (string.IsNullOrEmpty(model.Description))
			DescriptionPanel.Visibility = Visibility.Collapsed;

		if (!model.OffersToSave)
			SaveBox.Visibility = Visibility.Collapsed;

		if (string.IsNullOrEmpty(model.Description) && !model.OffersToSave)
			NotesPanel.Visibility = Visibility.Collapsed;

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
