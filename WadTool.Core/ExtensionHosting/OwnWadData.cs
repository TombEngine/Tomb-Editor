using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Threading;
using WadTool.Extensions;
using WadTool.Sessions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Reads what one extension keeps in the open wads.
/// </summary>
/// <param name="extension">The extension.</param>
/// <param name="workspace">The open wads.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class OwnWadData(ExtensionManifest extension, IWadWorkspace workspace, IUiDispatcher? dispatcher = null) : IOwnWadData
{
    /// <inheritdoc />
    public Task<ExtensionData?> ReadAsync(WadPlace place, CancellationToken cancellationToken = default)
    {
        WadArea area = WadPlaces.GetArea(place);

        return dispatcher.RunOnUiThreadAsync(() => workspace.Get(area) is { } session ? OwnData.Get(session.Wad.ExtensionParts, extension) : null, cancellationToken);
    }
}
