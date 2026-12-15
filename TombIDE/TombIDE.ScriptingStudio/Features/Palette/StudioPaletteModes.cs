using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Editor;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Controllers.WorkspaceSymbols;
using Nickelony.CodeKit.LanguageFeatures.WorkspaceSymbols;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Files;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Localization;
using TombIDE.ScriptingStudio.Navigation;
using TombLib.Scripting.Languages;
using TombLib.Workbench.Palette;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.Palette;

/// <summary>
/// Offers the modes of the palette that depend on the project (plan T47d): files (<c>Ctrl+P</c>, with the entry filter of the Explorer), the symbols of the editor
/// (<c>@</c> and <c>@:</c>), go to line (<c>:</c>), the symbols of the workspace (<c>#</c>), the open editors (<c>edt </c>) and the Script Catalog (<c>%</c>). The commands
/// mode belongs to the palette host itself.
/// </summary>
/// <remarks>
/// <para>
/// The palette host lives as long as the application, the studio as long as a project, so the modes are added when the studio starts and taken away with their handles
/// when it stops. The providers are the ones of the libraries; the studio supplies what they ask for: the active editor, the open tabs, the files below the script folder and
/// the jump. A language with document symbols and no server of its own (IrisScript, GameFlow, TRX) gets its workspace symbols from its outline
/// (<see cref="OutlineWorkspaceSymbolProvider"/>); a language with a server (Lua) answers by the server.
/// </para>
/// </remarks>
internal sealed class StudioPaletteModes(
	PaletteHost palette,
	DocumentSession documents,
	INavigationService navigation,
	LanguageBindingRegistry bindings,
	DocumentAccess access,
	ExplorerViewModel explorer,
	ScriptCatalogViewModel catalog,
	ReferenceDescriptionService descriptions,
	ILocalizationService localization,
	ControlStrings strings,
	ILogger<StudioPaletteModes> logger) : IStudioStartupStep, IDisposable
{
	private readonly List<IDisposable> _handles = [];
	private readonly List<OutlineWorkspaceSymbolProvider> _outlineProviders = [];

	private FileQuickPickProvider? _files;

	/// <summary>
	/// Gets the provider of the files mode, or <see langword="null"/> before the studio starts.
	/// </summary>
	internal IQuickPickProvider? Files => _files;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		// The provider walks the script folder and watches it only when the mode is first queried, so a project that never opens the palette pays nothing for it.
		_files = new FileQuickPickProvider(
			[explorer.RootPath],
			LocalPathComparisonPolicy.CaseInsensitive,
			OpenFileAsync,
			ListOpenTabs,
			new FileQuickPickOptions
			{
				EntryFilter = explorer.EntryFilter,
				UnsavedText = localization["~TombIDE.Palette.Unsaved"],
				Placeholder = localization["~TombIDE.Palette.Files.Placeholder"],
				EmptyText = localization["~TombIDE.Palette.Files.Empty"]
			},
			logger,
			ReportFault);

		Add(PaletteModes.Files, _files);
		Add(PaletteModes.DocumentSymbols, new DocumentSymbolQuickPickProvider(GetSymbolDocument, strings.Fill(new DocumentSymbolQuickPickOptions { GroupByKind = false }), ReportFault));
		Add(PaletteModes.DocumentSymbolsByKind, new DocumentSymbolQuickPickProvider(GetSymbolDocument, strings.Fill(new DocumentSymbolQuickPickOptions { GroupByKind = true }), ReportFault));
		Add(PaletteModes.Line, new GoToLineQuickPickProvider(GetActiveEditor, strings.Fill(GoToLineQuickPickOptions.Default)));
		Add(PaletteModes.WorkspaceSymbols, new WorkspaceSymbolQuickPickProvider(GetWorkspaceProviders, OpenSymbolAsync, documents.IdentityPolicy, strings.Fill(new WorkspaceSymbolQuickPickOptions { RootFolderPaths = [explorer.RootPath] }), ReportFault));
		Add(PaletteModes.OpenEditors, new OpenEditorsQuickPickProvider(ListOpenTabs, Activate, documents.IdentityPolicy, strings.Fill(new OpenEditorsQuickPickOptions { RootFolderPaths = [explorer.RootPath], UnsavedText = localization["~TombIDE.Palette.Unsaved"] })));
		Add(PaletteModes.ScriptCatalog, new ScriptCatalogQuickPickProvider(catalog, descriptions, localization));

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		foreach (IDisposable handle in _handles)
			handle.Dispose();

		_handles.Clear();
		_files?.Dispose();
	}

	private void Add(PaletteMode mode, IQuickPickProvider provider)
		=> _handles.Add(palette.AddMode(mode, provider));

	private void ReportFault(Exception exception)
		=> logger.LogWarning(exception, "A mode of the palette contained a fault.");

	private CodeEditor? GetActiveEditor()
		=> documents.ActiveView?.Editor.GetCodeEditor();

	// The symbols of the active editor, or nothing while no document with a symbol provider is active.
	private SymbolDocumentDescriptor? GetSymbolDocument()
	{
		if (documents.ActiveView is not { } view || view.Features?.DocumentSymbols is not { } provider || view.DocumentUri is not { } uri)
			return null;

		return new SymbolDocumentDescriptor(provider, uri, view.Editor.Text, view.Editor.GetCodeEditor());
	}

	internal IReadOnlyList<IWorkspaceSymbolProvider> GetWorkspaceProviders()
	{
		var providers = new List<IWorkspaceSymbolProvider>();

		foreach (ActiveBinding binding in bindings.Bindings)
		{
			LanguageFeatures features = binding.GetFeatures().Features;

			if (features.WorkspaceSymbols is { } server)
			{
				providers.Add(server);
			}
			else if (features.DocumentSymbols is not null)
			{
				var outline = new OutlineWorkspaceSymbolProvider(binding, bindings, access);

				_outlineProviders.Add(outline);
				providers.Add(outline);
			}
		}

		return providers;
	}

	internal IReadOnlyList<OpenTabDescriptor> ListOpenTabs()
		=> [.. documents.Layout.Groups
			.SelectMany(static group => group.Tabs)
			.Where(static tab => tab.Tag is IStudioEditor && tab.DocumentUri.LocalPath is not null)
			.Select(tab => new OpenTabDescriptor(DocumentSession.GetTitle(tab), tab.DocumentUri, documents.IsModified(tab.DocumentUri)))];

	private void Activate(OpenTabDescriptor descriptor)
	{
		if (descriptor.DocumentUri.LocalPath is { } path)
			_ = navigation.GoToAsync(NavigationTarget.ForFile(path));
	}

	internal async Task OpenFileAsync(FileOpenRequest request, CancellationToken cancellationToken)
	{
		// A file that is not there is the navigation's to refuse; opening it here would make a new empty document.
		if (request.Position is not { } position || !File.Exists(request.FilePath))
		{
			_ = await navigation.GoToAsync(NavigationTarget.ForFile(request.FilePath), cancellationToken: cancellationToken).ConfigureAwait(true);

			return;
		}

		// The file opens first, behind the active tab so the history still records the place that the user leaves, and the line is resolved against the text that the
		// document shows: a negative line counts from the end of that text, and no second reading of the file on the thread of the palette is needed.
		EditorTab? tab = await documents.OpenAsync(request.FilePath, activate: false, cancellationToken: cancellationToken).ConfigureAwait(true);

		// A file that could not be opened was logged by the open, and the navigation would only try it again.
		if (tab is null)
			return;

		// The line count of the text on show; an editor with no text view (the string table) counts the text of the document in the store, which counts lines the same way.
		int lineCount = DocumentSession.GetView(tab) is { } view
			? view.Editor.Document.LineCount
			: documents.Store.TryGetSnapshot(tab.DocumentUri, out DocumentSnapshot? snapshot) ? snapshot.Text.LineCount : 0;

		// A line and a column typed after the name are one-based; the target is zero-based, and the navigation clamps both to the text. Without any line count a negative line
		// has nothing to count from the end of, so the file opens as it is.
		int? line = lineCount > 0 ? position.ResolveLine(lineCount) : position.LineNumber >= 0 ? position.ResolveLine(int.MaxValue) : null;

		NavigationTarget target = line is { } resolved
			? NavigationTarget.ForPosition(request.FilePath, resolved - 1, Math.Max(0, (position.ColumnNumber ?? 1) - 1))
			: NavigationTarget.ForFile(request.FilePath);

		_ = await navigation.GoToAsync(target, cancellationToken: cancellationToken).ConfigureAwait(true);
	}

	private Task OpenSymbolAsync(WorkspaceSymbol symbol, CancellationToken cancellationToken)
		=> navigation.GoToAsync(new NavigationTarget(symbol.Location.DocumentUri, symbol.Location.Range), cancellationToken: cancellationToken);
}
