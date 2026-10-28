#nullable enable

using CommunityToolkit.Mvvm.Messaging.Messages;
using Nickelony.LanguageServer.Provider.Abstractions;

namespace TombIDE.ScriptingStudio.Messaging;

/// <summary>
/// Signals that the Lua language server failed to start.
/// </summary>
public sealed class LuaStartupFailedMessage(StartupFailure failure)
	: ValueChangedMessage<StartupFailure>(failure);
