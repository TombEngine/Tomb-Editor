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
