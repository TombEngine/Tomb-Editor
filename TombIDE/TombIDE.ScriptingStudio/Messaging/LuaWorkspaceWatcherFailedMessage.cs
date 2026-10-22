#nullable enable

using CommunityToolkit.Mvvm.Messaging.Messages;
using Nickelony.LanguageServer.Abstractions;

namespace TombIDE.ScriptingStudio.Messaging;

/// <summary>
/// Signals that the Lua workspace file watcher failed.
/// </summary>
public sealed class LuaWorkspaceWatcherFailedMessage(WorkspaceFileWatcherFailure failure)
	: ValueChangedMessage<WorkspaceFileWatcherFailure>(failure);
