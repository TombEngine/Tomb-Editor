using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Breadcrumbs;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Controllers.StickyScroll;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Breadcrumbs;
using Nickelony.CodeKit.LanguageFeatures.Wpf.StickyScroll;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// What the editor shows from the document symbols of its language: the path of the caret in the breadcrumb bar above the editor
/// and the headers of the scopes around the first visible line, pinned at the top of the view (sticky scroll).
/// </summary>
/// <remarks>
/// <para>
/// One <see cref="DocumentSymbolController"/> asks the provider after each edit settles and both features read its snapshot, so
/// the provider is asked once for the two of them. Each feature is switched on and off by the settings
/// (<see cref="ScriptEditorSettings.Breadcrumbs"/> and <see cref="ScriptEditorSettings.StickyScroll"/>); a feature that is off
/// leaves its control out (the bar collapsed, no strip over the text) and the symbols keep being kept for the one that is on.
/// </para>
/// <para>
/// What counts as a scope is the language's: the ranges of the symbols its provider answers (the sections of an IrisScript file,
/// the functions of a Lua file, the objects of a TRX level file).
/// </para>
/// </remarks>
internal sealed class SymbolFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly BreadcrumbBar _bar;
	private readonly ILogger? _logger;

	private BreadcrumbsController? _breadcrumbs;
	private StickyScrollController? _stickyScroll;
	private StickyScrollStrip? _strip;

	public SymbolFeature(TextEditor editor, DocumentUri documentUri, IDocumentSymbolProvider provider, BreadcrumbBar bar, Func<DocumentUri, object?>? fileIconFor, ILogger? logger)
	{
		_editor = editor;
		_bar = bar;
		_logger = logger;

		Symbols = DocumentSymbolControllerFactory.Create(editor.GetCodeEditor(), documentUri, provider, logger: logger);

		// The first segment of the path is the file, which the symbols do not name.
		bar.FileName = documentUri.LocalPath is { } path ? Path.GetFileName(path) : string.Empty;
		bar.FileIcon = fileIconFor?.Invoke(documentUri);
	}

	/// <summary>
	/// Gets the controller that keeps the symbols of the document and that the breadcrumbs and the sticky scroll read.
	/// </summary>
	public DocumentSymbolController Symbols { get; }

	/// <summary>
	/// Gets a value indicating whether the breadcrumbs follow the caret.
	/// </summary>
	public bool HasBreadcrumbs => _breadcrumbs is not null;

	/// <summary>
	/// Gets a value indicating whether headers are pinned over the text.
	/// </summary>
	public bool HasStickyScroll => _stickyScroll is not null;

	/// <summary>
	/// Gets the headers that are pinned over the text now, from the outermost scope to the innermost; empty while sticky scroll
	/// is off or the first visible line is inside no scope.
	/// </summary>
	public IReadOnlyList<StickyScrollHeader> StickyHeaders => _strip?.Headers ?? [];

	/// <summary>
	/// Switches the breadcrumbs and the sticky scroll on or off as the settings say.
	/// </summary>
	/// <param name="settings">The settings to apply.</param>
	public void Apply(ScriptEditorSettings settings)
	{
		SetBreadcrumbs(settings.Breadcrumbs);
		SetStickyScroll(settings.StickyScroll);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		SetStickyScroll(false);
		SetBreadcrumbs(false);

		Symbols.Dispose();
	}

	private void SetBreadcrumbs(bool enabled)
	{
		if (enabled == (_breadcrumbs is not null))
			return;

		if (enabled)
		{
			_bar.Visibility = Visibility.Visible;
			_breadcrumbs = BreadcrumbsControllerFactory.Create(_editor.GetCodeEditor(), Symbols, _bar, _logger);

			return;
		}

		_breadcrumbs?.Dispose();
		_breadcrumbs = null;

		_bar.SetSegments([]);
		_bar.Visibility = Visibility.Collapsed;
	}

	private void SetStickyScroll(bool enabled)
	{
		if (enabled == (_stickyScroll is not null))
			return;

		if (enabled)
		{
			_strip = new StickyScrollStrip();
			_stickyScroll = StickyScrollControllerFactory.Create(_editor.TextArea, Symbols, _strip, logger: _logger);

			return;
		}

		// Disposing the controller removes the strip from the layers of the text view.
		_stickyScroll?.Dispose();
		_stickyScroll = null;
		_strip = null;
	}
}
