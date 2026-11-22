#nullable enable

using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.Lsp.Provider.Abstractions;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.UI.Editors;
using TombLib.Scripting.UI.Lua;

namespace TombIDE.ScriptingStudio.Lua;

internal sealed class LuaTrackedDocumentStateService(ITextEditorHost textEditorHost, ILanguageServerFeatureProvider intellisenseProvider)
{
	private readonly ITextEditorHost _textEditorHost = textEditorHost ?? throw new ArgumentNullException(nameof(textEditorHost));
	private readonly ILanguageServerFeatureProvider _intellisenseProvider = intellisenseProvider ?? throw new ArgumentNullException(nameof(intellisenseProvider));

	public IReadOnlyList<Diagnostic> GetDiagnostics(string filePath)
		=> _intellisenseProvider.GetDiagnostics(DocumentUri.FromLocalPath(filePath)).Diagnostics;

	public void OpenDocument(LuaEditor editor)
	{
		ArgumentNullException.ThrowIfNull(editor);

		_intellisenseProvider.OpenDocument(DocumentUri.FromLocalPath(editor.FilePath), editor.Text);
		ApplyTrackedState(editor);
	}

	public void UpdateDocument(LuaEditor editor)
	{
		ArgumentNullException.ThrowIfNull(editor);

		_intellisenseProvider.UpdateDocument(DocumentUri.FromLocalPath(editor.FilePath), editor.Text);
	}

	public void RenameDocument(string oldFilePath, string newFilePath, LuaEditor editor)
	{
		ArgumentNullException.ThrowIfNull(editor);

		_intellisenseProvider.RenameDocument(DocumentUri.FromLocalPath(oldFilePath), DocumentUri.FromLocalPath(newFilePath), editor.Text);
	}

	public void ApplyTrackedState(LuaEditor editor)
	{
		ArgumentNullException.ThrowIfNull(editor);

		ApplyDiagnosticsToEditor(editor, _intellisenseProvider.GetDiagnostics(DocumentUri.FromLocalPath(editor.FilePath)).Diagnostics);
		ApplySemanticTokensToEditor(editor, _intellisenseProvider.GetSemanticTokens(DocumentUri.FromLocalPath(editor.FilePath)).Tokens);
	}

	public void ApplyTrackedStateToEditors(string filePath)
	{
		var documentUri = DocumentUri.FromLocalPath(filePath);
		IReadOnlyList<Diagnostic> diagnostics = _intellisenseProvider.GetDiagnostics(documentUri).Diagnostics;
		IReadOnlyList<SemanticToken> semanticTokens = _intellisenseProvider.GetSemanticTokens(documentUri).Tokens;

		ApplyDiagnosticsUpdate(filePath, diagnostics);
		ApplySemanticTokensUpdate(filePath, semanticTokens);
	}

	public void ApplyDiagnosticsUpdate(string filePath, IReadOnlyList<Diagnostic> diagnostics)
	{
		foreach (LuaEditor editor in GetOpenLuaEditors(filePath))
			ApplyDiagnosticsToEditor(editor, diagnostics);
	}

	public void ApplySemanticTokensUpdate(string filePath, IReadOnlyList<SemanticToken> semanticTokens)
	{
		foreach (LuaEditor editor in GetOpenLuaEditors(filePath))
			ApplySemanticTokensToEditor(editor, semanticTokens);
	}

	private IEnumerable<LuaEditor> GetOpenLuaEditors(string filePath)
		=> _textEditorHost.GetOpenEditors(filePath).OfType<LuaEditor>();

	private static void ApplyDiagnosticsToEditor(LuaEditor editor, IReadOnlyList<Diagnostic> diagnostics)
		=> editor.SetDiagnostics(editor.LiveErrorUnderlining ? diagnostics : []);

	private static void ApplySemanticTokensToEditor(LuaEditor editor, IReadOnlyList<SemanticToken> semanticTokens)
		=> editor.SetSemanticTokens(semanticTokens ?? []);
}
