using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Engines;

/// <summary>
/// The quirks of the built-in engines, keyed by engine id. This is one of the two places that know which engine is which (the other is the catalog).
/// </summary>
public sealed class EngineQuirkProvider : IEngineQuirkProvider
{
	// TRNG Community Edition has no quirks: its Lua files open with the Lua language and no API library. A quirk that writes API stubs and a .luarc.json into the script
	// folder, as the one of the Tomb Engine does (TenApiStubs), is where the completion of its API would come from.
	private readonly Dictionary<string, IEngineQuirks> _quirks = new()
	{
		[EngineIds.Ten] = new TombEngineQuirks()
	};

	/// <inheritdoc/>
	public IEngineQuirks For(EngineDefinition engine)
		=> _quirks.TryGetValue(engine.Id, out IEngineQuirks? quirks) ? quirks : NoQuirks.Instance;

	private sealed class NoQuirks : IEngineQuirks
	{
		public static readonly NoQuirks Instance = new();

		public Task AfterInstallAsync(InstallContext context, CancellationToken cancellationToken = default)
			=> Task.CompletedTask;

		public Task<IReadOnlyList<string>> CompleteOpenedProjectAsync(Project project, IdeResources resources, CancellationToken cancellationToken = default)
			=> Task.FromResult<IReadOnlyList<string>>([]);

		public Task<IReadOnlyList<string>> AfterUpdateAsync(UpdateContext context, CancellationToken cancellationToken = default)
			=> Task.FromResult<IReadOnlyList<string>>([]);
	}
}
