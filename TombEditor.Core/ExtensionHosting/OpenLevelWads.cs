using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads the wads and the sounds of the open level for extensions.
/// </summary>
/// <param name="sessions">Gives the open level.</param>
/// <param name="reader">Copies what the wads hold.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class OpenLevelWads(ILevelSessionHost sessions, LevelWadReader reader, IUiDispatcher? dispatcher = null) : ILevelWads
{
    /// <inheritdoc />
    public Task<LevelWads?> ReadAsync(CancellationToken cancellationToken = default)
        => dispatcher.RunOnUiThreadAsync(() => sessions.Current is { } session ? reader.Read(session.Level.Settings) : null, cancellationToken);

    /// <inheritdoc />
    public async Task<WadModel?> ReadModelAsync(WadSlot slot, CancellationToken cancellationToken = default)
    {
        Task<WadModel?> read = await dispatcher.RunOnUiThreadAsync(() => Read(sessions.Current?.Level, slot, cancellationToken), cancellationToken).ConfigureAwait(false);

        return await read.ConfigureAwait(false);
    }

    private Task<WadModel?> Read(Level? level, WadSlot slot, CancellationToken cancellationToken)
        => level is not null && reader.Find(level.Settings, slot) is { } found ? WadModelReader.ReadAsync(found.Content, found.Name, cancellationToken) : Task.FromResult<WadModel?>(null);
}
