using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombLib.Scripting.Wpf.Editor;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The line ending item of the status bar (owner feedback 2): "LF", "CRLF" or "Mixed" for the document of the active tab, which opens a menu that converts every line ending to
/// LF or to CRLF.
/// </summary>
/// <remarks>
/// The item follows the active tab and every change of its document (a conversion, a reopen, a rename, typing that changed the style), and collapses when no document with a
/// file is open. It sits behind the encoding item, as in VS Code.
/// </remarks>
internal sealed class LineEndingStatusContributor : IStatusBarContributor, IDisposable
{
	private readonly DocumentSession _documents;
	private readonly DocumentEncodingService _encodings;
	private readonly LineEndingService _lineEndings;
	private readonly ILocalizationService _localization;
	private readonly ILogger<LineEndingStatusContributor> _logger;
	private readonly Button _button = StatusBarItems.CreateButton();

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="LineEndingStatusContributor"/> class.
	/// </summary>
	/// <param name="documents">The documents whose active tab the item follows.</param>
	/// <param name="encodings">Reads the format of the document.</param>
	/// <param name="lineEndings">The conversion that the menu runs.</param>
	/// <param name="localization">The texts of the item and the menu.</param>
	/// <param name="logger">The logger.</param>
	public LineEndingStatusContributor(
		DocumentSession documents,
		DocumentEncodingService encodings,
		LineEndingService lineEndings,
		ILocalizationService localization,
		ILogger<LineEndingStatusContributor> logger)
	{
		_documents = documents;
		_encodings = encodings;
		_lineEndings = lineEndings;
		_localization = localization;
		_logger = logger;

		_button.Click += HandleClick;
		_documents.ActiveViewChanged += HandleChanged;
		_documents.Coordinator.AttachedDocumentChanged += HandleDocumentChanged;

		Update();
	}

	/// <summary>
	/// Gets the item, for the tests.
	/// </summary>
	public Button Button => _button;

	/// <inheritdoc/>
	public IEnumerable<StatusBarSegment> CreateSegments()
	{
		yield return new StatusBarSegment("lineEnding", StatusBarZone.Right, 55, _button);
	}

	/// <summary>
	/// Builds the menu of the item for the active tab.
	/// </summary>
	/// <returns>The menu, or <see langword="null"/> when no tab with a file is open.</returns>
	public ContextMenu? CreateMenu()
	{
		if (_documents.ActiveView is not { DocumentUri: { } documentUri } view || !_encodings.TryGetFormat(documentUri, out TextFileFormat format))
			return null;

		var menu = new ContextMenu { PlacementTarget = _button, Placement = PlacementMode.Top };

		foreach (LineTerminatorStyle style in LineEndingService.Styles)
		{
			LineTerminatorStyle chosen = style;

			// The conversion changes the text, so an editor that is read-only (a library stub) only shows the menu.
			var item = new MenuItem { Header = style.GetDisplayName(), IsCheckable = true, IsChecked = format.LineTerminatorStyle == style, IsEnabled = !view.Editor.IsReadOnly };

			item.Click += (_, _) => _ = RunAsync(view, chosen);
			_ = menu.Items.Add(item);
		}

		return menu;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_button.Click -= HandleClick;
		_documents.ActiveViewChanged -= HandleChanged;
		_documents.Coordinator.AttachedDocumentChanged -= HandleDocumentChanged;
	}

	private async Task RunAsync(ScriptEditorView view, LineTerminatorStyle style)
	{
		try
		{
			_ = await _lineEndings.ConvertAsync(view, style).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The conversion of the line endings from the status bar failed.");
		}

		Update();
	}

	private void HandleClick(object sender, RoutedEventArgs e)
	{
		if (CreateMenu() is { } menu)
			menu.IsOpen = true;
	}

	private void HandleChanged(object? sender, EventArgs e)
		=> Update();

	private void HandleDocumentChanged(object? sender, AttachedDocumentChangedEventArgs e)
	{
		if (_documents.ActiveEditor?.DocumentUri is { } active && _documents.IdentityPolicy.Comparer.Equals(active, e.Snapshot.DocumentUri))
			Update();
	}

	private void Update()
	{
		if (_documents.ActiveView?.DocumentUri is not { } documentUri || !_encodings.TryGetFormat(documentUri, out TextFileFormat format))
		{
			_button.Visibility = Visibility.Collapsed;

			return;
		}

		string name = format.LineTerminatorStyle.GetDisplayName();

		_button.Content = name;
		_button.ToolTip = _localization[format.LineTerminatorStyle == LineTerminatorStyle.Mixed ? "~TombIDE.StatusBar.LineEndingMixedTip" : "~TombIDE.StatusBar.LineEndingTip"];
		_button.Visibility = Visibility.Visible;
	}
}
