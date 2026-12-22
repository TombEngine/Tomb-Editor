using Nickelony.CodeKit.Editor.Commands;
using Nickelony.CodeKit.Editor.Context;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// Describes the commands of <see cref="AgentCommands"/>: the editor commands of the library, the build and the search in the files.
/// </summary>
/// <remarks>
/// They are apart from the class that runs them, which holds views of the editor: the command reference is made where no WPF is (<see cref="StudioAgentReference"/>), and a type with a view in it
/// cannot be loaded there.
/// </remarks>
internal static class AgentCommandDescriptors
{
	/// <summary>The most matches that one call of <c>search.query</c> answers.</summary>
	public const int MaxSearchResults = 200;

	/// <summary>
	/// Creates the commands.
	/// </summary>
	/// <param name="context">The context that <c>editor.getContext</c> reads.</param>
	/// <param name="hooks">What the editor commands call to open, read, check and change a document.</param>
	/// <param name="identityPolicy">Compares the documents.</param>
	/// <param name="scriptFolder">The full path of the script folder, which the paths of the commands are relative to.</param>
	/// <param name="buildAsync">Runs <c>build.start</c>.</param>
	/// <param name="findInFilesAsync">Runs <c>search.query</c>.</param>
	/// <returns>The commands.</returns>
	public static IReadOnlyList<CommandDescriptor> Create(
		EditorContextService context,
		EditorCommandHooks hooks,
		DocumentIdentityPolicy identityPolicy,
		string scriptFolder,
		Func<CommandContext, CancellationToken, Task<string>> buildAsync,
		Func<FindInFilesArguments, CommandContext, CancellationToken, Task<FindInFilesResult>> findInFilesAsync)
		=>
		[
			.. EditorCommandFactory.CreateCommands(context, hooks, identityPolicy, new EditorCommandOptions { WorkspaceRootFolderPaths = [scriptFolder], AdditionalDocumentSchemes = [] }),
			CommandDescriptor
				.Create<string>(AgentCommandIds.Build, CommandKind.Action, buildAsync)
				.WithTitle("Build the Script")
				.WithCategory("Build")
				.WithDescription("Builds the script of the project the way the Build command of the user does: every modified document is saved first, then the compiler runs. The answer says whether it succeeded; the problems are in editor.getWorkspaceDiagnostics."),
			CommandDescriptor
				.Create<FindInFilesArguments, FindInFilesResult>(AgentCommandIds.FindInFiles, CommandKind.Query, findInFilesAsync)
				.WithTitle("Find in Files")
				.WithCategory("Search")
				.WithDescription($"Searches the files of the script folder for a text or a regular expression, the unsaved text of open documents included, and lists the matches with their file, line and character (zero-based). At most {MaxSearchResults} matches are returned; narrow the search with include globs when it says there are more.")
		];
}
