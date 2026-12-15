using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombIDE.ScriptingStudio.Documents;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The encoding item of the status bar (plan T47a, T10): the encoding of the file of the active tab ("Windows-1252", "UTF-8 with BOM"), which opens a
/// menu with "Reopen with Encoding" and "Save with Encoding".
/// </summary>
/// <remarks>
/// The item follows the active tab and every change of its document (a reopen, a save with another encoding, a rename). It collapses when no tab is
/// open. The right zone of the status bar holds the build state, the server state, this item, and the zoom last.
/// </remarks>
internal sealed class EncodingStatusContributor : IStatusBarContributor, IDisposable
{
	private readonly DocumentSession _documents;
	private readonly DocumentEncodingService _encodings;
	private readonly ILocalizationService _localization;
	private readonly ILogger<EncodingStatusContributor> _logger;
	private readonly Button _button = StatusBarItems.CreateButton();

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="EncodingStatusContributor"/> class.
	/// </summary>
	/// <param name="documents">The documents whose active tab the item follows.</param>
	/// <param name="encodings">The reopen and save actions of the menu.</param>
	/// <param name="localization">The texts of the item and the menu.</param>
	/// <param name="logger">The logger.</param>
	public EncodingStatusContributor(
		DocumentSession documents,
		DocumentEncodingService encodings,
		ILocalizationService localization,
		ILogger<EncodingStatusContributor> logger)
	{
		_documents = documents;
		_encodings = encodings;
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
		yield return new StatusBarSegment("encoding", StatusBarZone.Right, 50, _button);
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

	/// <summary>
	/// Builds the menu of the item for the active tab.
	/// </summary>
	/// <returns>The menu, or <see langword="null"/> when no tab with a file is open.</returns>
	public ContextMenu? CreateMenu()
	{
		if (_documents.ActiveEditor?.DocumentUri is not { } documentUri || !_encodings.TryGetFormat(documentUri, out TextFileFormat current))
			return null;

		var reopen = new MenuItem { Header = _localization["~TombIDE.StatusBar.ReopenWithEncoding"] };

		// A byte-order mark decides the encoding of a file that has one, so the list of encodings ignores the mark.
		foreach (TextEncoding encoding in DocumentFormats.Listed.Select(static format => format.Encoding).Distinct())
		{
			TextEncoding chosen = encoding;

			reopen.Items.Add(CreateItem(encoding.DisplayName, current.Encoding == encoding, () => _encodings.ReopenAsync(documentUri, chosen)));
		}

		var save = new MenuItem { Header = _localization["~TombIDE.StatusBar.SaveWithEncoding"] };

		foreach (TextFileFormat format in DocumentFormats.Listed)
		{
			TextFileFormat chosen = format;

			save.Items.Add(CreateItem(format.EncodingDisplayName, current.Encoding == format.Encoding && current.HasBom == format.HasBom, () => _encodings.SaveWithEncodingAsync(documentUri, chosen)));
		}

		var menu = new ContextMenu { PlacementTarget = _button, Placement = PlacementMode.Top };

		_ = menu.Items.Add(reopen);
		_ = menu.Items.Add(save);

		return menu;
	}

	private MenuItem CreateItem(string header, bool isChecked, Func<Task<bool>> action)
	{
		var item = new MenuItem { Header = header, IsCheckable = true, IsChecked = isChecked };

		item.Click += (_, _) => _ = RunAsync(action);

		return item;
	}

	private async Task RunAsync(Func<Task<bool>> action)
	{
		try
		{
			_ = await action().ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "An encoding action of the status bar failed.");
		}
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
		if (_documents.ActiveEditor?.DocumentUri is not { } documentUri || !_encodings.TryGetFormat(documentUri, out TextFileFormat format))
		{
			_button.Visibility = Visibility.Collapsed;

			return;
		}

		_button.Content = format.EncodingDisplayName;
		_button.ToolTip = _localization.Format("~TombIDE.StatusBar.EncodingTip", format.EncodingDisplayName, format.LineTerminatorStyle.GetDisplayName());
		_button.Visibility = Visibility.Visible;
	}
}
