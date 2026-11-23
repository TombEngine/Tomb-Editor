using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Bookmarks;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.Wpf.Editor;

/// <summary>
/// What a script editor needs from the application that hosts it: the places the editor cannot reach on its own, because
/// they touch other documents, the workspace or the shell.
/// </summary>
/// <remarks>
/// Every member is optional except <see cref="DocumentIdentity"/>, which the application must pass so that the editors compare
/// documents as its store does. A feature that needs a missing callback is not wired (a code action without
/// <see cref="ApplyEditAsync"/> has nowhere to put its edit, so there is no light bulb), and the editor keeps working
/// without it.
/// </remarks>
public sealed record ScriptEditorServices
{
	/// <summary>
	/// Gets the callback that applies a workspace edit (a code action, a quick fix) to every document it names, in one undo
	/// step; the studio supplies the applier of its document store. It returns whether the whole edit was applied, so that a
	/// refused or partly applied edit is logged by the editor instead of passing unseen.
	/// </summary>
	public Func<WorkspaceEdit, Task<bool>>? ApplyEditAsync { get; init; }

	/// <summary>
	/// Gets the callback that shows a definition, type definition, declaration or implementation that lies in another
	/// document and returns whether it was shown. Without it, such a location is reported as not navigated.
	/// </summary>
	public Func<DefinitionLocation, CancellationToken, Task<bool>>? NavigateToLocationAsync { get; init; }

	/// <summary>
	/// Gets the callback that opens the target of a document link (an <c>#INCLUDE</c> file, a <c>require</c> path) and returns
	/// whether it was opened. Without it, a link is underlined but a Ctrl+click opens nothing.
	/// </summary>
	public Func<DocumentUri, CancellationToken, Task<bool>>? OpenLinkAsync { get; init; }

	/// <summary>
	/// Gets the callback that runs a command that a code lens or a completion item names, for commands the application
	/// itself answers (find references, for example). A command it does not answer goes to the provider that offered it.
	/// </summary>
	public Func<CodeActionCommand, CancellationToken, Task<bool>>? RunCommandAsync { get; init; }

	/// <summary>
	/// Gets the store that keeps the bookmarks of the documents, or <see langword="null"/> to keep them in memory only. The studio
	/// passes a <see cref="BookmarkWorkspaceStore"/> over the state folder of the project (<c>.tide\state</c>); the editor reads
	/// and writes the bookmarks of its document there and never looks at a sidecar file.
	/// </summary>
	public IBookmarkStore? BookmarkStore { get; init; }

	/// <summary>
	/// Gets the callback that asks the user a yes or no question with the given text and returns the answer. The commands that
	/// ask first (clear all bookmarks) never open a dialog themselves; without this callback they do nothing.
	/// </summary>
	public Func<string, Task<bool>>? ConfirmAsync { get; init; }

	/// <summary>
	/// Gets the navigation history of the workbench (one for all the editors of a window), or <see langword="null"/> for none. With
	/// it, each editor reports its caret, edits and focus to the history (<see cref="ScriptEditorView.NavigationObserver"/>), and
	/// each go to definition and Ctrl+click records the place it leaves, so the back and forward commands work without a call from
	/// the studio. The workbench owns the history and its commands; the editor only feeds it.
	/// </summary>
	public NavigationHistory? NavigationHistory { get; init; }

	/// <summary>
	/// Gets the document identity policy of the document store, so the controllers compare document URIs exactly as the store does
	/// (one policy for the store, the coordinator and the editors, so the path comparison cannot drift between them). It has no
	/// default, because a studio that forgot to pass the policy of its store would drift without a sign. A view built without services
	/// uses <see cref="DocumentIdentityPolicy"/> as it comes, which is right for a window with no store of its own.
	/// </summary>
	public required DocumentIdentityPolicy DocumentIdentity { get; init; }

	/// <summary>
	/// Gets the logger that receives the contained failures of the feature controllers, or <see langword="null"/> to log nothing.
	/// </summary>
	public ILogger? Logger { get; init; }

	/// <summary>
	/// Gets the user-visible texts of the editor. The application fills them from its localization service.
	/// </summary>
	public ScriptEditorLabels Labels { get; init; } = new();
}
