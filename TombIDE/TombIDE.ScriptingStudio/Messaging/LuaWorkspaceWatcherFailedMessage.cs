#nullable enable

using CommunityToolkit.Mvvm.Messaging.Messages;
using Nickelony.Lsp.Provider.Abstractions;

namespace TombIDE.ScriptingStudio.Messaging;

/// <summary>
/// Signals that the Lua workspace file watcher failed.
/// </summary>
public sealed class LuaWorkspaceWatcherFailedMessage(WorkspaceFileWatchFailure failure)
	: ValueChangedMessage<WorkspaceFileWatchFailure>(failure);
