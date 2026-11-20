using Nickelony.Toolkit.KeyBindings;

namespace TombEditor.Tests.ScriptingStudio;

/// <summary>
/// In-memory overrides store for the scripting-studio test services.
/// </summary>
internal sealed class KeyBindingTestStore : IKeyBindingOverrideStore
{
	public Task<KeyBindingOverrides> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(new KeyBindingOverrides());

	public Task<bool> SaveAsync(KeyBindingOverrides snapshot, CancellationToken cancellationToken) => Task.FromResult(true);
}
