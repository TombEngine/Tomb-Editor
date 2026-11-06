#nullable enable

using CommunityToolkit.Mvvm.Messaging.Messages;
using Nickelony.CodeKit.LanguageFeatures.Navigation;

namespace TombIDE.ScriptingStudio.Messaging;

/// <summary>
/// Requests navigation to a Lua definition location.
/// </summary>
public sealed class LuaDefinitionNavigationMessage(DefinitionLocation location)
	: ValueChangedMessage<DefinitionLocation>(location);
