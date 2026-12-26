using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Bookmarks;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;

namespace TombLib.Scripting.Wpf.Editor;

/// <summary>
/// What a script editor needs from the application that hosts it: the places the editor cannot reach on its own, because
/// they touch other documents, the workspace or the shell.
/// </summary>
/// <remarks>
/// Every member is optional except <see cref="IdentityPolicy"/>, which the application must pass so that the editors compare
/// documents as its store does. A feature that needs a missing callback is not wired (a code action without
/// <see cref="ApplyEditAsync"/> has nowhere to put its edit, so there is no light bulb), and the editor keeps working
/// without it.
/// </remarks>
public sealed record ScriptEditorServices
{
	/// <summary>
	/// Gets what adds a link of the host to the hover card of a symbol (the studio offers "Open in Script Catalog"), or <see langword="null"/> for none. It is asked each time a hover shows, on the
	/// UI thread, and gets the document of the editor and the hover that the language answered.
	/// </summary>
	public Func<DocumentUri, HoverInformation, ScriptHoverLink?>? CreateHoverLink { get; init; }

	/// <summary>
	/// Gets what opens a link that <see cref="CreateHoverLink"/> made, or <see langword="null"/> for none.
	/// </summary>
	public Func<Uri, CancellationToken, Task<bool>>? OpenHoverLinkAsync { get; init; }

	/// <summary>
	/// Gets what gives the keys of the command that does the same as a link of the hover card for the caret (the text of the shortcut, such as <c>F12</c>), or <see langword="null"/> for a
	/// link that shows no keys. It is asked each time a hover shows, on the UI thread.
	/// </summary>
	public Func<ScriptHoverAction, string?>? GetHoverActionShortcut { get; init; }

	/// <summary>
	/// Gets what lists the references to the item at an offset of a document, which the link <see cref="ScriptHoverAction.FindReferences"/> of the hover card runs (the studio shows them in its
	/// references pane), or <see langword="null"/> for none, which leaves the link out of the card.
	/// </summary>
	public Func<DocumentUri, int, CancellationToken, Task>? FindReferencesAtAsync { get; init; }

	/// <summary>
	/// Gets what finds the TextMate grammar file of a language of the application by the name that a fenced code block of a popup gives it (<c>lua</c>), or <see langword="null"/> when no
	/// language has that name. The editor colors the code of its own language by itself, so the callback answers for the other languages of the workspace; without it, a fence that names
	/// another language is left to the renderer.
	/// </summary>
	public Func<string, string?>? ResolveGrammar { get; init; }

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
	/// Gets what gives a segment of the breadcrumb bar, and an entry of its list, the icon of its symbol (an image of 16 by 16 or a new element for each call), or <see langword="null"/> for none.
	/// </summary>
	public Func<DocumentSymbol, object?>? BreadcrumbIconFor { get; init; }

	/// <summary>
	/// Gets what gives the file segment of the breadcrumb bar its icon (an image of 16 by 16 or a new element for each call, which keeps the icon right when the theme changes), or <see langword="null"/> for none.
	/// </summary>
	public Func<DocumentUri, object?>? BreadcrumbFileIconFor { get; init; }

	/// <summary>
	/// Gets what gives a row of the completion popup its icon by the kind of the item, or <see langword="null"/> for rows without one. The popup asks on each read, on the UI thread, so
	/// the application keeps the images it returns.
	/// </summary>
	public Func<CompletionItem, ImageSource?>? GetCompletionImage { get; init; }

	/// <summary>
	/// Gets the store that keeps the bookmarks of the documents, or <see langword="null"/> to keep them in memory only. The studio
	/// passes a <see cref="BookmarkWorkspaceStore"/> over the state folder of the project (<c>.tide\state</c>); the editor reads
	/// and writes the bookmarks of its document there and never looks at a sidecar file.
	/// </summary>
	public IBookmarkStore? BookmarkStore { get; init; }

	/// <summary>
	/// Gets the callback that asks the user a yes or no question with the given text and caption (the title of the box) and returns
	/// the answer. The commands that ask first (clear all bookmarks) never open a dialog themselves; without this callback they do nothing.
	/// </summary>
	public Func<string, string, Task<bool>>? ConfirmAsync { get; init; }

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
	public required DocumentIdentityPolicy IdentityPolicy { get; init; }

	/// <summary>
	/// Gets the logger that receives the contained failures of the feature controllers, or <see langword="null"/> to log nothing.
	/// </summary>
	public ILogger? Logger { get; init; }

	/// <summary>
	/// Gets the user-visible texts of the editor. The application fills them from its localization service.
	/// </summary>
	public ScriptEditorLabels Labels { get; init; } = new();
}

/// <summary>
/// A link that the host adds to the hover card of a symbol.
/// </summary>
/// <param name="Text">The text of the link.</param>
/// <param name="Target">The address of the link, which <see cref="ScriptEditorServices.OpenHoverLinkAsync"/> receives when it is clicked (its scheme is the host's own).</param>
public sealed record ScriptHoverLink(string Text, Uri Target);
