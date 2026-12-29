#nullable enable

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Workbench.Commands;
using WadTool.Documents;
using WadTool.Extensions;
using WadTool.Features.Main;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Opens, saves and closes the wads for the extensions, through the operations of the main window.
/// </summary>
/// <param name="shell">The operations of the main window.</param>
/// <param name="workspace">The open wads.</param>
/// <param name="wads">Knows the revision of each wad.</param>
/// <param name="files">Runs the operations and says how they ended.</param>
/// <param name="runs">Knows the group of edits that a call comes from.</param>
public sealed class WadFilesByPath(WadToolShell shell, IWadWorkspace workspace, IOpenWads wads, WadFileRuns files, ExtensionRuns runs) : IWadFiles
{
    /// <inheritdoc />
    public Task<WadFileOutcome> OpenAsync(WadPlace place, string file, CancellationToken cancellationToken = default)
    {
        WadArea area = WadPlaces.GetArea(place);

        WadFileRuns.CheckPath(file);

        return files.RunAsync(() => files.GetOutcome(area is WadArea.Destination ? shell.OpenDestination(file) : shell.OpenSource(file)), cancellationToken);
    }

    /// <inheritdoc />
    public Task<WadFileOutcome> CreateAsync(string engine, CancellationToken cancellationToken = default)
    {
        TRVersion.Game[] versions = [.. TRVersion.NativeVersions.Where(version => EngineCatalog.GetName(version) == engine)];

        if (versions.Length == 0)
            throw new ArgumentException($"WadTool makes no wads for an engine \"{engine}\".", nameof(engine));

        return files.RunAsync(() => files.GetOutcome(shell.NewWad(versions[0])), cancellationToken);
    }

    /// <inheritdoc />
    public Task<WadFileOutcome> SaveAsync(string? file = null, long? expectedRevision = null, CancellationToken cancellationToken = default)
    {
        if (file is not null)
            CheckNewFile(file);

        // The UI thread need not know who asked it.
        ExtensionRun? run = runs.Current;

        return files.RunAsync(() => Save(file, expectedRevision, run), cancellationToken);
    }

    /// <inheritdoc />
    public Task<WadFileOutcome> ConvertToTombEngineAsync(string file, bool acceptsLosses = false, long? expectedRevision = null, CancellationToken cancellationToken = default)
    {
        CheckNewFile(file);

        ExtensionRun? run = runs.Current;

        return files.RunAsync(() => Convert(file, acceptsLosses, expectedRevision, run), cancellationToken);
    }

    /// <inheritdoc />
    public Task<WadFileOutcome> CloseAsync(WadPlace place, long? expectedRevision = null, CancellationToken cancellationToken = default)
    {
        WadArea area = WadPlaces.GetArea(place);
        ExtensionRun? run = runs.Current;

        return files.RunAsync(() => Close(area, expectedRevision, run), cancellationToken);
    }

    private WadFileOutcome Save(string? file, long? expectedRevision, ExtensionRun? run)
    {
        if (workspace.Destination is not { } destination)
            return files.Refuse(RefusalKind.NothingOpen, "NoDestinationWad");

        if (Check(WadArea.Destination, expectedRevision, run) is { } refused)
            return refused;

        WadDocumentState document = WadDocumentState.Of(destination);

        if ((file ?? document.FileName) is not { } target)
            return files.Refuse(RefusalKind.NotPossible, "ExtensionFileNoName");

        return file is null && !document.NeedsSave ? new WadFileOutcome(OutcomeKind.Unchanged) : files.GetOutcome(shell.SaveTo(Path.ChangeExtension(target, WadFiles.Wad2Extension)));
    }

    private WadFileOutcome Convert(string file, bool acceptsLosses, long? expectedRevision, ExtensionRun? run)
    {
        if (workspace.Destination is not { Wad: { } wad })
            return files.Refuse(RefusalKind.NothingOpen, "NoDestinationWad");

        if (Check(WadArea.Destination, expectedRevision, run) is { } refused)
            return refused;

        if (EngineSpec.OfOrUnknown(wad.GameVersion).Wads.HasTombEngineSlots)
            return files.Refuse(RefusalKind.NotPossible, "ExtensionFileIsTombEngine");

        if (IsOfOlderWad())
            return files.Refuse(RefusalKind.NotPossible, "ExtensionFileOfOlderWad");

        WadConversionLosses found = WadEngineConversion.FindLosses(wad);

        ConversionLosses? losses = found.IsEmpty ? null : new ConversionLosses
        {
            WithoutSlot = [.. found.WithoutSlot.Select(WadSlots.GetSlot)],
            Overwritten = [.. found.Overwritten.Select(WadSlots.GetSlot)],
            AnimatedTextures = found.AnimatedTextures,
            Notes = found.Notes
        };

        if (losses is not null && !acceptsLosses)
            return files.Refuse(RefusalKind.NotPossible, "ExtensionFileLosses") with { Losses = losses };

        CommandEnd end = shell.ConvertToTombEngine(file);

        // Asked about unsaved changes, the user can have saved the older wad to this file.
        WadFileOutcome outcome = !end.IsDone && IsOfOlderWad() ? files.Refuse(RefusalKind.NotPossible, "ExtensionFileOfOlderWad") : files.GetOutcome(end);

        return outcome with { Losses = losses };

        bool IsOfOlderWad()
            => workspace.Destination is { Wad: { } current } && WadFileService.IsOwnFile(current, file);
    }

    private WadFileOutcome Close(WadArea area, long? expectedRevision, ExtensionRun? run)
    {
        if (workspace.Get(area) is null)
            return new WadFileOutcome(OutcomeKind.Unchanged);

        return Check(area, expectedRevision, run) ?? files.GetOutcome(shell.Close(area));
    }

    private static void CheckNewFile(string file)
    {
        WadFileRuns.CheckPath(file);

        if (!WadFiles.IsWad2(file))
            throw new ArgumentException($"\"{file}\" does not end with .wad2.", nameof(file));
    }

    private WadFileOutcome? Check(WadArea area, long? expectedRevision, ExtensionRun? run)
    {
        if (area is WadArea.Destination && workspace.Destination is { } destination && run?.CanChange(destination) == false)
            return files.Refuse(RefusalKind.NothingOpen, "ExtensionEditOtherWad");

        return expectedRevision is { } expected && expected != wads.GetRevision(WadPlaces.GetPlace(area)) ? files.Refuse(RefusalKind.Changed, "ExtensionEditWadChanged") : null;
    }
}
