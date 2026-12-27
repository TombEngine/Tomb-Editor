#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Windows.Interop;
using TombLib.Wad;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Threading;
using WadTool.Documents;
using WadTool.Extensions;
using WadTool.History;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Runs the changes that an extension makes to the destination wad.
/// </summary>
/// <param name="extension">The name of the extension, which the undo list shows.</param>
/// <param name="workspace">The open wads.</param>
/// <param name="content">Finds and copies objects.</param>
/// <param name="text">The texts of WadTool.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class WadEdits(string extension, IWadWorkspace workspace, WadContentService content, ILocalizationService text, IUiDispatcher? dispatcher = null) : IWadEdits
{
    /// <inheritdoc />
    public WadEditOutcome Run(string title, Action<IWadEdit> change)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(change);

        // A program whose UI thread has ended changes nothing any more.
        var outcome = new WadEditOutcome(WadEditOutcomeKind.Unavailable);

        dispatcher.RunOnUiThread(() => outcome = RunNow(title, change));

        return outcome;
    }

    private WadEditOutcome RunNow(string title, Action<IWadEdit> change)
    {
        if (workspace.Destination is not { } destination)
            return CreateUnavailable("NoDestinationWad");

        WadHistory history = WadHistory.Of(destination);

        if (history.IsRecording)
            return CreateUnavailable("ExtensionEditRunning");

        // A window over the main window works with objects of the wad and puts them back when it closes.
        if (WadEditorSessions.Of(destination).Sessions.Count > 0 || ComponentDispatcher.IsThreadModal)
            return CreateUnavailable("ExtensionEditWindowOpen");

        MainSelection? selection = workspace.MainSelection is { WadArea: WadArea.Destination } selected ? selected : null;
        var edit = new WadEdit(content, selection?.Id);

        // Only the lighting is changed in the meshes themselves, and the objects that get a new one are not known yet.
        List<WadMesh> meshes = WadObjectOperations.GatherObjectMeshes(destination.Wad, [.. destination.Wad.Moveables.Keys, .. destination.Wad.Statics.Keys], out _);

        try
        {
            bool isChanged = history.RunWhole(extension + ": " + title, () => change(edit), Announce, meshes, WadMeshParts.Lighting);

            return new WadEditOutcome(isChanged ? WadEditOutcomeKind.Done : WadEditOutcomeKind.Unchanged);
        }
        finally
        {
            edit.End();
        }

        void Announce()
        {
            if (selection is not null)
                workspace.MainSelection = edit.Selected is { } id && destination.Wad.Contains(id) ? new MainSelection { WadArea = WadArea.Destination, Id = id } : null;

            WadDocumentState.Of(destination).NotifyChanged();
        }
    }

    private WadEditOutcome CreateUnavailable(string reason)
        => new(WadEditOutcomeKind.Unavailable, text["~WadToolCommands." + reason]);
}
