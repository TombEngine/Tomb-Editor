using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using System.IO;
using Nickelony.Toolkit.LocalPaths;
using TombIDE.ScriptingStudio.Automation;
using TombLib.Scripting;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// The test-only integration of the IrisScript + Lua stand-in profile: a level request edits a script of each language in one edit, so the tests
/// can see that one request over two languages is one undo step. It never ships.
/// </summary>
/// <remarks>
/// The IrisScript half is the block of the TR4 integration appended to <c>Script.txt</c>; the Lua half appends <c>Levels["name"] = true</c> to <c>Levels.lua</c>.
/// </remarks>
internal sealed class IrisScriptLuaIntegration(ScriptWorkspace workspace, IDocumentSnapshotSource snapshots) : IEngineScriptIntegration
{
	public static readonly ScriptIntegrationId Id = new("testIrisScriptLua");

	private string ScriptFile => Path.Combine(workspace.ScriptFolder, "Script.txt");

	private string LuaFile => Path.Combine(workspace.ScriptFolder, "Levels.lua");

	public async Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken)
	{
		ITextSnapshot? script = await snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false);
		ITextSnapshot? lua = await snapshots.GetSnapshotAsync(LuaFile, cancellationToken).ConfigureAwait(false);

		return new LevelScriptStatus(
			script is not null && script.GetText(0, script.TextLength).Contains("Name= " + levelName, StringComparison.Ordinal),
			lua is not null && lua.GetText(0, lua.TextLength).Contains("Levels[\"" + levelName + "\"]", StringComparison.Ordinal));
	}

	public async Task<WorkspaceEdit> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken)
	{
		var changes = new List<WorkspaceChange>();

		if (await snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is { } script)
		{
			TextEdit block = SnapshotEdits.Insert(script, script.TextLength, Environment.NewLine + IrisScriptIntegration.CreateLevelBlock(level) + Environment.NewLine);

			changes.Add(new TextDocumentEdit(DocumentUri.FromLocalPath(ScriptFile), [block]));
		}

		if (await snapshots.GetSnapshotAsync(LuaFile, cancellationToken).ConfigureAwait(false) is { } lua)
		{
			TextEdit append = SnapshotEdits.Insert(lua, lua.TextLength, $"Levels[\"{level.LevelName}\"] = true{Environment.NewLine}");

			changes.Add(new TextDocumentEdit(DocumentUri.FromLocalPath(LuaFile), [append]));
		}

		return new WorkspaceEdit(changes);
	}

	public Task<WorkspaceEdit> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken)
		=> Task.FromResult(new WorkspaceEdit([]));

	public Task<WorkspaceEdit> RemoveLevelAsync(string levelName, CancellationToken cancellationToken)
		=> Task.FromResult(new WorkspaceEdit([]));

	/// <summary>The factory that makes the integration known to the router.</summary>
	public sealed class Factory(IDocumentSnapshotSource snapshots) : IScriptIntegrationFactory
	{
		public ScriptIntegrationId Id => IrisScriptLuaIntegration.Id;

		public IEngineScriptIntegration Create(ScriptWorkspace workspace)
			=> new IrisScriptLuaIntegration(workspace, snapshots);
	}
}
