using System;
using System.Collections.Generic;
using System.Threading;
using TombLib.Services;
using TombLib.Wad;

namespace WadTool.Tests.Characterization;

/// <summary>
/// A <see cref="WadToolClass"/> without a window: the synchronization context that <c>WadToolClass.RaiseEvent</c> needs, a default
/// configuration (never loaded from or saved to the user settings) and the events that the operations raise, collected for assertions.
/// </summary>
internal sealed class ToolScope : IDisposable
{
    private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;

    /// <param name="context">The synchronization context of the test thread while the scope lives, or <see langword="null"/> for one that runs
    /// every callback at once.</param>
    public ToolScope(SynchronizationContext? context = null)
    {
        SynchronizationContext.SetSynchronizationContext(context ?? new SynchronizationContext());
        Tool = new WadToolClass(new Configuration());
        Tool.EditorEventRaised += OnEditorEvent;
    }

    public WadToolClass Tool { get; }

    /// <summary>Gets the owner to pass to the operations that take one: a window that does not exist (handle zero). No dialog opens for it.</summary>
    public IWindowOwner Owner { get; } = new NoWindowOwner();

    /// <summary>Gets the messages that the operations sent to the user, as "Type: text".</summary>
    public List<string> Messages { get; } = [];

    /// <summary>Gets the number of times that an operation reported a change of the destination wad.</summary>
    public int DestinationChanges { get; private set; }

    public Wad2 Destination
    {
        get => Tool.DestinationWad;
        set => Tool.DestinationWad = value;
    }

    public Wad2 Source
    {
        get => Tool.SourceWad;
        set => Tool.SourceWad = value;
    }

    public void Dispose()
    {
        Tool.EditorEventRaised -= OnEditorEvent;
        Tool.Dispose();
        SynchronizationContext.SetSynchronizationContext(_previousContext);
    }

    private void OnEditorEvent(IEditorEvent editorEvent)
    {
        switch (editorEvent)
        {
            case WadToolClass.MessageEvent message:
                Messages.Add(message.Type + ": " + message.Message);
                break;

            case WadToolClass.DestinationWadChangedEvent:
                DestinationChanges++;
                break;
        }
    }

    private sealed class NoWindowOwner : IWindowOwner
    {
        public nint Handle => 0;
    }
}
