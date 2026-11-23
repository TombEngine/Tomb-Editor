using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.Toolkit.LocalPaths;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// What the editors ask of the studio when a jump leaves their document: show a definition in another document, open the target of a link.
/// </summary>
/// <remarks>
/// The navigation service implements it and sets it on the <see cref="DocumentSession"/>. Until it is set, an editor reports such a jump as
/// not navigated.
/// </remarks>
internal interface IEditorNavigationHandler
{
	/// <summary>
	/// Shows a definition that lies in another document.
	/// </summary>
	/// <param name="location">The definition.</param>
	/// <param name="cancellationToken">A token that cancels the jump.</param>
	/// <returns><see langword="true"/> when the location was shown.</returns>
	Task<bool> NavigateToLocationAsync(DefinitionLocation location, CancellationToken cancellationToken);

	/// <summary>
	/// Opens the target of a document link.
	/// </summary>
	/// <param name="target">The target document.</param>
	/// <param name="cancellationToken">A token that cancels the open.</param>
	/// <returns><see langword="true"/> when the target was opened.</returns>
	Task<bool> OpenLinkAsync(DocumentUri target, CancellationToken cancellationToken);
}
