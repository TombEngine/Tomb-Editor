using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The segments of the status bar that follow the string table of the active tab (parity recheck P14): the row of the selected string in its section and the zoom of the
/// grid, with the button that resets it. The segments of <see cref="EditorStatusContributor"/> follow the text view, so they collapse while a table is shown, and these
/// collapse while a text editor or nothing is shown.
/// </summary>
/// <remarks>
/// The grid selects one string at a time and has one column of text, so the old "Column" and "Selected" items of the editor of WinForms (the column of the cell, the number of
/// selected cells) have nothing to say here and are not shown.
/// </remarks>
internal sealed class StringTableStatusContributor : IStatusBarContributor, IDisposable
{
	private readonly DocumentSession _documents;
	private readonly ILocalizationService _localization;
	private readonly TextBlock _row = StatusBarItems.CreateText(isVisible: false);
	private readonly Button _zoom = StatusBarItems.CreateButton();

	private StringTableViewModel? _table;
	private StringTableSectionViewModel? _section;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="StringTableStatusContributor"/> class.
	/// </summary>
	/// <param name="documents">The documents whose active editor the segments follow.</param>
	/// <param name="localization">The texts of the segments.</param>
	public StringTableStatusContributor(DocumentSession documents, ILocalizationService localization)
	{
		_documents = documents;
		_localization = localization;

		_zoom.ToolTip = localization["~TombIDE.StatusBar.ResetZoomTip"];
		_zoom.Click += (_, _) => _table?.ResetZoomCommand.Execute(null);
		_zoom.Visibility = Visibility.Collapsed;

		documents.ActiveViewChanged += HandleActiveViewChanged;

		Rebind();
	}

	/// <summary>
	/// Gets the item that shows the row, for the tests.
	/// </summary>
	public TextBlock Row => _row;

	/// <summary>
	/// Gets the item that shows the zoom and resets it, for the tests.
	/// </summary>
	public Button Zoom => _zoom;

	/// <inheritdoc/>
	public IEnumerable<StatusBarSegment> CreateSegments()
	{
		yield return new StatusBarSegment("stringTableRow", StatusBarZone.Left, 10, _row);
		yield return new StatusBarSegment("stringTableZoom", StatusBarZone.Right, 90, _zoom);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_documents.ActiveViewChanged -= HandleActiveViewChanged;

		Detach();
	}

	private void HandleActiveViewChanged(object? sender, EventArgs e)
		=> Rebind();

	private void Rebind()
	{
		StringTableViewModel? active = (_documents.ActiveEditor as StringTableEditor)?.ViewModel;

		if (!ReferenceEquals(active, _table))
		{
			Detach();

			_table = active;

			if (active is not null)
			{
				active.PropertyChanged += HandleTablePropertyChanged;
				Follow(active.SelectedSection);
			}
		}

		Update();
	}

	private void Detach()
	{
		if (_table is not null)
			_table.PropertyChanged -= HandleTablePropertyChanged;

		Follow(null);

		_table = null;
	}

	private void Follow(StringTableSectionViewModel? section)
	{
		if (ReferenceEquals(section, _section))
			return;

		if (_section is not null)
			_section.PropertyChanged -= HandleSectionPropertyChanged;

		_section = section;

		if (section is not null)
			section.PropertyChanged += HandleSectionPropertyChanged;
	}

	private void HandleTablePropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(StringTableViewModel.SelectedSection))
			Follow(_table?.SelectedSection);

		if (e.PropertyName is nameof(StringTableViewModel.SelectedSection) or nameof(StringTableViewModel.Zoom) or nameof(StringTableViewModel.ZoomPercent))
			Update();
	}

	private void HandleSectionPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(StringTableSectionViewModel.SelectedRow))
			Update();
	}

	private void Update()
	{
		if (_table is null)
		{
			_row.Visibility = Visibility.Collapsed;
			_zoom.Visibility = Visibility.Collapsed;

			return;
		}

		if (_section is { SelectedRow: { } selected } section && section.Rows.IndexOf(selected) is >= 0 and int index)
		{
			_row.Text = _localization.Format("~TombIDE.StatusBar.StringRow", index + 1, section.Rows.Count);
			_row.Visibility = Visibility.Visible;
		}
		else
		{
			_row.Visibility = Visibility.Collapsed;
		}

		if (_table.ZoomPercent == 100)
		{
			_zoom.Visibility = Visibility.Collapsed;
		}
		else
		{
			_zoom.Content = _localization.Format("~TombIDE.StatusBar.Zoom", _table.ZoomPercent);
			_zoom.Visibility = Visibility.Visible;
		}
	}
}
