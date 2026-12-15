using CommunityToolkit.Mvvm.ComponentModel;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Settings;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The screen shape that every full-screen preview of the Game page shows its picture on (design U16, U17): one choice for the page, 16:9 until the user chooses another, and remembered
/// per user. It replaces the 4:3 or 16:9 choice of the old Utilities page.
/// </summary>
public sealed class ScreenShapeSelection : ObservableObject
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IIdeSettingsStore _settings;
	private ScreenShape _selected = ScreenShape.SixteenByNine;

	/// <summary>
	/// Creates the selection.
	/// </summary>
	/// <param name="settings">The settings of the IDE, where the choice is kept.</param>
	public ScreenShapeSelection(IIdeSettingsStore settings)
		=> _settings = settings;

	/// <summary>Gets the shapes that the chip offers, narrowest first.</summary>
	public IReadOnlyList<ScreenShape> Standard => ScreenShape.Standard;

	/// <summary>Gets the shape that the previews show.</summary>
	public ScreenShape Selected
	{
		get => _selected;
		private set
		{
			if (SetProperty(ref _selected, value))
				Changed?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>Raised after the shape changed, for every preview to draw again.</summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Reads the shape that the user chose in an earlier run.
	/// </summary>
	/// <returns>A task that is complete when the shape is read.</returns>
	public async Task LoadAsync()
	{
		try
		{
			IdeSettings settings = await _settings.LoadAsync();

			if (settings.GamePreviewShape is { Width: > 0, Height: > 0 } shape)
				Selected = shape;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The screen shape of the previews could not be read; 16:9 is shown.");
		}
	}

	/// <summary>
	/// Chooses the shape of the previews and remembers it.
	/// </summary>
	/// <param name="shape">The shape.</param>
	/// <returns>A task that is complete when the shape is kept.</returns>
	public async Task SelectAsync(ScreenShape shape)
	{
		if (shape == _selected)
			return;

		Selected = shape;

		try
		{
			_ = await _settings.UpdateAsync(current => current with { GamePreviewShape = shape });
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The screen shape {0} could not be kept.", shape);
		}
	}
}
