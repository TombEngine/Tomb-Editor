using Nickelony.Toolkit.KeyBindings;

namespace TombEditor.Tests.ScriptingStudio;

/// <summary>
/// In-memory overrides store for the scripting-studio test services.
/// </summary>
internal sealed class KeyBindingTestStore : IKeyBindingOverrideStore
{
	public KeyBindingOverrides Load() => new();

	public bool Save(KeyBindingOverrides snapshot) => true;
}