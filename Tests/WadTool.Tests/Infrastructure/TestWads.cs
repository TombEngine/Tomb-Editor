using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.CodeAnalysis;
using TombLib.Wad;
using WadTool.Documents;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.Tests.Infrastructure;

/// <summary>
/// The open wads of a test container by role, as a test arranges and reads them: a wad set in a role takes it as the file operations put it there (a destination that replaces
/// another is marked unsaved, and <see langword="null"/> closes the role), and the unsaved mark and the change notices go to the document state of the wad.
/// </summary>
/// <param name="services">The container of the test, which holds the workspace and the file operations of the program.</param>
internal sealed class TestWads(IServiceProvider services)
{
    private IWadWorkspace Workspace => services.GetRequiredService<IWadWorkspace>();

    /// <summary>Gets the destination wad, which the test opened first, or sets the wad of the role.</summary>
    [AllowNull]
    public Wad2 Destination
    {
        get => Get(WadArea.Destination);
        set => services.GetRequiredService<WadFileService>().Replace(WadArea.Destination, value);
    }

    /// <summary>Gets the source wad, which the test opened first, or sets the wad of the role.</summary>
    [AllowNull]
    public Wad2 Source
    {
        get => Get(WadArea.Source);
        set => services.GetRequiredService<WadFileService>().Replace(WadArea.Source, value);
    }

    /// <summary>Gets a value indicating whether the destination has changes that its file does not hold; <see langword="false"/> without a destination.</summary>
    public bool HasUnsavedChanges
        => Workspace.Destination is { } destination && WadDocumentState.Of(destination).HasUnsavedChanges;

    /// <summary>Marks the destination as matching its file, as a save does; nothing happens without a destination.</summary>
    public void MarkSaved()
        => DestinationState?.MarkSaved();

    /// <summary>Marks the destination as having changes that no undo step holds; nothing happens without a destination.</summary>
    public void MarkUnsaved()
        => DestinationState?.MarkUnsaved();

    /// <summary>Reports a change of the content of the wad of a role, as an operation that changed it does; nothing happens when the role is empty.</summary>
    /// <param name="area">The role.</param>
    public void NotifyChanged(WadArea area)
    {
        if (Workspace.Get(area) is { } session)
            WadDocumentState.Of(session).NotifyChanged();
    }

    private WadDocumentState? DestinationState
        => Workspace.Destination is { } destination ? WadDocumentState.Of(destination) : null;

    private Wad2 Get(WadArea area)
        => Workspace.Get(area)?.Wad ?? throw new InvalidOperationException("The test has not opened a wad in the " + area + " role.");
}
