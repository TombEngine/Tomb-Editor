using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombLib.Scripting.Wpf.Editing;
using TombLib.Scripting.Wpf.Editor;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The indentation item of the status bar (owner feedback 2): "Spaces: 4" or "Tab Size: 4" for the document of the active tab, which opens the menu that sets, detects
/// and converts the indentation. The tooltip says where the indentation comes from.
/// </summary>
/// <remarks>
/// The item follows the active tab and the indentation of its editor (<see cref="ScriptIndentation.Changed"/>), and collapses when no editor with a text is active.
/// </remarks>
internal sealed class IndentationStatusContributor : IStatusBarContributor, IDisposable
{
	private readonly DocumentSession _documents;
	private readonly IndentationMenu _menu;
	private readonly ILocalizationService _localization;
	private readonly Button _button = StatusBarItems.CreateButton();

	private ScriptEditorView? _view;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="IndentationStatusContributor"/> class.
	/// </summary>
	/// <param name="documents">The documents whose active editor the item follows.</param>
	/// <param name="menu">The menu that the item opens.</param>
	/// <param name="localization">The texts of the item.</param>
	public IndentationStatusContributor(DocumentSession documents, IndentationMenu menu, ILocalizationService localization)
	{
		_documents = documents;
		_menu = menu;
		_localization = localization;

		_button.Click += HandleClick;
		_documents.ActiveViewChanged += HandleActiveViewChanged;

		Rebind();
	}

	/// <summary>
	/// Gets the item, for the tests.
	/// </summary>
	public Button Button => _button;

	/// <inheritdoc/>
	public IEnumerable<StatusBarSegment> CreateSegments()
	{
		yield return new StatusBarSegment("indentation", StatusBarZone.Right, 30, _button);
	}

	/// <summary>
	/// Opens the whole menu of the active editor above the item.
	/// </summary>
	public void ShowMenu()
	{
		if (_view is not null)
			_menu.Create(_view, _button).IsOpen = true;
	}

	/// <summary>
	/// Opens the list of tab sizes of the active editor above the item.
	/// </summary>
	public void ShowSizeMenu()
	{
		if (_view is not null)
			_menu.CreateSizeMenu(_view, _button).IsOpen = true;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_button.Click -= HandleClick;
		_documents.ActiveViewChanged -= HandleActiveViewChanged;

		Detach();
	}

	private static string SourceKey(ScriptIndentationSource source)
		=> source switch
		{
			ScriptIndentationSource.Detected => "~TombIDE.StatusBar.IndentationDetected",
			ScriptIndentationSource.EditorConfig => "~TombIDE.StatusBar.IndentationEditorConfig",
			ScriptIndentationSource.Chosen => "~TombIDE.StatusBar.IndentationChosen",
			_ => "~TombIDE.StatusBar.IndentationDefault"
		};

	private void HandleClick(object sender, RoutedEventArgs e)
		=> ShowMenu();

	private void HandleActiveViewChanged(object? sender, EventArgs e)
		=> Rebind();

	private void HandleIndentationChanged(object? sender, EventArgs e)
		=> Update();

	private void Rebind()
	{
		ScriptEditorView? active = _documents.ActiveView;

		if (!ReferenceEquals(active, _view))
		{
			Detach();

			_view = active;

			if (active is not null)
				active.Indentation.Changed += HandleIndentationChanged;
		}

		Update();
	}

	private void Detach()
	{
		if (_view is not null)
			_view.Indentation.Changed -= HandleIndentationChanged;

		_view = null;
	}

	private void Update()
	{
		if (_view is not { } view)
		{
			_button.Visibility = Visibility.Collapsed;

			return;
		}

		ScriptIndentation indentation = view.Indentation;

		_button.Content = _localization.Format(indentation.InsertSpaces ? "~TombIDE.StatusBar.IndentationSpaces" : "~TombIDE.StatusBar.IndentationTabs", indentation.Size);
		_button.ToolTip = _localization[SourceKey(indentation.Source)];
		_button.Visibility = Visibility.Visible;
	}
}
