using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Breadcrumbs;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Breadcrumbs;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;
using System.Windows;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// What the editor shows from the document symbols of its language: the path of the caret in the breadcrumb bar above the editor.
/// </summary>
/// <remarks>
/// <para>
/// One <see cref="DocumentSymbolController"/> asks the provider after each edit settles and the features read its snapshot. The
/// breadcrumbs are switched on and off by the settings (<see cref="ScriptEditorSettings.Breadcrumbs"/>); while they are off the
/// bar is collapsed.
/// </para>
/// <para>
/// What counts as a symbol is the language's: the ranges its provider answers (the sections of a ClassicScript file, the functions
/// of a Lua file, the objects of a TRX level file).
/// </para>
/// </remarks>
internal sealed class SymbolFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly BreadcrumbBar _bar;
	private readonly ILogger? _logger;

	private BreadcrumbsController? _breadcrumbs;

	public SymbolFeature(TextEditor editor, DocumentUri documentUri, IDocumentSymbolProvider provider, BreadcrumbBar bar, ILogger? logger)
	{
		_editor = editor;
		_bar = bar;
		_logger = logger;

		Symbols = DocumentSymbolControllerFactory.Create(editor.GetCodeEditor(), documentUri, provider, logger: logger);

		// The first segment of the path is the file, which the symbols do not name.
		bar.FileName = documentUri.LocalPath is { } path ? Path.GetFileName(path) : string.Empty;
	}

	/// <summary>
	/// Gets the controller that keeps the symbols of the document and that the breadcrumbs read.
	/// </summary>
	public DocumentSymbolController Symbols { get; }

	/// <summary>
	/// Gets a value indicating whether the breadcrumbs follow the caret.
	/// </summary>
	public bool HasBreadcrumbs => _breadcrumbs is not null;

	/// <summary>
	/// Switches the breadcrumbs on or off as the settings say.
	/// </summary>
	/// <param name="settings">The settings to apply.</param>
	public void Apply(ScriptEditorSettings settings)
		=> SetBreadcrumbs(settings.Breadcrumbs);

	/// <inheritdoc/>
	public void Dispose()
	{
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

		_bar.ShowPath([]);
		_bar.Visibility = Visibility.Collapsed;
	}
}
