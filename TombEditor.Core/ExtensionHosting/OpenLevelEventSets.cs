using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads the event sets of the open level for extensions.
/// </summary>
/// <param name="sessions">Gives the open level.</param>
/// <param name="level">Knows the revision of the level.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class OpenLevelEventSets(ILevelSessionHost sessions, IOpenLevel level, IUiDispatcher? dispatcher = null) : ILevelEventSets
{
    /// <inheritdoc />
    public IReadOnlyList<NodeFunctionInfo> Functions => [.. ScriptingUtils.NodeFunctions.Select(EventSetValues.Read)];

    /// <inheritdoc />
    public Task<LevelEventSets?> ReadAsync(CancellationToken cancellationToken = default)
        => dispatcher.RunOnUiThreadAsync(() => sessions.Current is { } session ? Read(session.Level.Settings) : null, cancellationToken);

    private LevelEventSets Read(LevelSettings settings)
        => new(level.Revision, [.. settings.VolumeEventSets.Concat(settings.GlobalEventSets).Select(EventSetValues.Read)]);
}
