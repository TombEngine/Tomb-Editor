using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.Toolkit.LocalPaths;
using System.Threading.Tasks;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The rename of the name at the caret: the question whether the name can be renamed and the edits that rename it. The
/// application asks for the new name (a command never opens a dialog) and applies the edits to every document they name.
/// </summary>
internal sealed class RenameFeature(TextEditor editor, DocumentUri documentUri, IRenameProvider provider)
{
	/// <summary>
	/// Asks whether the name at the caret can be renamed, and what its current text is.
	/// </summary>
	/// <returns>The answer of the provider.</returns>
	public Task<RenamePreparationResult> PrepareAsync()
		=> provider.PrepareRenameAsync(new RenamePreparationRequest(documentUri, editor.Text, editor.CaretOffset));

	/// <summary>
	/// Asks for the edits that rename the name at the caret.
	/// </summary>
	/// <param name="newName">The new name.</param>
	/// <returns>The edits, or <see langword="null"/> when the provider has none.</returns>
	public Task<WorkspaceEdit?> GetEditsAsync(string newName)
		=> provider.GetRenameEditsAsync(new RenameRequest(documentUri, editor.Text, editor.CaretOffset, newName));
}
