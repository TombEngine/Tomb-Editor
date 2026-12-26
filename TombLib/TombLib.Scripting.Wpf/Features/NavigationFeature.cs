using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Navigation;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Editing;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The moves of one editor to the place a name is defined: go to definition (with Ctrl+click), type definition, declaration and
/// implementation, and the search for references. A location in another document goes to the application, which opens it.
/// </summary>
internal sealed class NavigationFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly DocumentUri _documentUri;
	private readonly IDefinitionProvider? _definitions;
	private readonly ITypeDefinitionProvider? _typeDefinitions;
	private readonly IDeclarationProvider? _declarations;
	private readonly IImplementationProvider? _implementations;
	private readonly IReferenceProvider? _references;
	private readonly Func<DefinitionLocation, CancellationToken, Task<bool>>? _navigateAsync;
	private readonly IDisposable? _pointerNavigation;

	public NavigationFeature(
		TextEditor editor,
		DocumentUri documentUri,
		IDefinitionProvider? definitions,
		ITypeDefinitionProvider? typeDefinitions,
		IDeclarationProvider? declarations,
		IImplementationProvider? implementations,
		IReferenceProvider? references,
		Func<DefinitionLocation, CancellationToken, Task<bool>>? navigateAsync,
		ILogger? logger)
	{
		_editor = editor;
		_documentUri = documentUri;
		_definitions = definitions;
		_typeDefinitions = typeDefinitions;
		_declarations = declarations;
		_implementations = implementations;
		_references = references;
		_navigateAsync = navigateAsync;

		// A Ctrl+click navigates to the definition; the click is claimed before the selection of the editor sees it.
		_pointerNavigation = definitions is null
			? null
			: editor.TextArea.AttachGoToDefinitionOnClick(documentUri, definitions, tryNavigateToOtherDocumentAsync: navigateAsync, logger: logger);
	}

	/// <summary>
	/// Gets a value indicating whether the language answers definition requests.
	/// </summary>
	public bool CanGoToDefinition => _definitions is not null;

	/// <summary>
	/// Gets a value indicating whether the language answers type definition requests.
	/// </summary>
	public bool CanGoToTypeDefinition => _typeDefinitions is not null;

	/// <summary>
	/// Gets a value indicating whether the language answers declaration requests.
	/// </summary>
	public bool CanGoToDeclaration => _declarations is not null;

	/// <summary>
	/// Gets a value indicating whether the language answers implementation requests.
	/// </summary>
	public bool CanGoToImplementation => _implementations is not null;

	/// <summary>
	/// Gets a value indicating whether the language answers reference requests.
	/// </summary>
	public bool CanFindReferences => _references is not null;

	/// <summary>
	/// Moves the caret to the definition of the name at the caret.
	/// </summary>
	/// <returns><see langword="true"/> when the caret or the application moved to a definition.</returns>
	public Task<bool> GoToDefinitionAsync()
		=> GoToDefinitionAtAsync(_editor.CaretOffset);

	/// <summary>
	/// Moves the caret to the definition of the name at an offset: the call that a Ctrl+click makes, and that the go to definition command makes for the caret.
	/// </summary>
	/// <param name="offset">The offset of the name.</param>
	/// <returns><see langword="true"/> when the caret or the application moved to a definition.</returns>
	public Task<bool> GoToDefinitionAtAsync(int offset)
	{
		return _definitions is { } provider
			? _editor.GetCodeEditor().GoToDefinitionAsync(_documentUri, provider, offset, _navigateAsync)
			: Task.FromResult(false);
	}

	/// <summary>
	/// Moves the caret to the type definition of the name at the caret.
	/// </summary>
	/// <returns><see langword="true"/> when the caret or the application moved to a type definition.</returns>
	public Task<bool> GoToTypeDefinitionAsync()
	{
		return _typeDefinitions is { } provider
			? _editor.GetCodeEditor().GoToTypeDefinitionAsync(_documentUri, provider, _editor.CaretOffset, _navigateAsync)
			: Task.FromResult(false);
	}

	/// <summary>
	/// Moves the caret to the declaration of the name at the caret.
	/// </summary>
	/// <returns><see langword="true"/> when the caret or the application moved to a declaration.</returns>
	public Task<bool> GoToDeclarationAsync()
	{
		return _declarations is { } provider
			? _editor.GetCodeEditor().GoToDeclarationAsync(_documentUri, provider, _editor.CaretOffset, _navigateAsync)
			: Task.FromResult(false);
	}

	/// <summary>
	/// Finds the implementations of the name at the caret and moves to the one it names.
	/// </summary>
	/// <returns>The implementations the provider found, and whether the editor moved to the only one; nothing when the language has no such provider.</returns>
	public async Task<ImplementationResult> GoToImplementationAsync()
	{
		if (_implementations is not { } provider)
			return ImplementationResult.None;

		ImplementationNavigationResult result = await _editor.GetCodeEditor().GoToImplementationAsync(_documentUri, provider, _editor.CaretOffset, _navigateAsync).ConfigureAwait(true);

		return new ImplementationResult(result.Locations, result.Navigated);
	}

	/// <summary>
	/// Finds every reference to the name at the caret, for the references pane of the application.
	/// </summary>
	/// <returns>The references; empty when the language has no reference provider.</returns>
	public Task<IReadOnlyList<ReferenceLocation>> FindReferencesAsync()
		=> FindReferencesAtAsync(_editor.CaretOffset);

	/// <summary>
	/// Finds every reference to the name at an offset, for the references pane of the application: what the link of the hover card asks, for the item under the pointer.
	/// </summary>
	/// <param name="offset">The offset of the name.</param>
	/// <returns>The references; empty when the language has no reference provider.</returns>
	public Task<IReadOnlyList<ReferenceLocation>> FindReferencesAtAsync(int offset)
	{
		return _references is { } provider
			? provider.GetReferencesAsync(new ReferenceRequest(_documentUri, _editor.Text, offset))
			: Task.FromResult<IReadOnlyList<ReferenceLocation>>([]);
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _pointerNavigation?.Dispose();
}
