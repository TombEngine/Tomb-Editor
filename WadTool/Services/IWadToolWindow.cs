#nullable enable

using System.Collections.Generic;
using System.Windows;
using TombLib.Services;
using TombLib.Wad;
using TombLib.WPF;

namespace WadTool.Services;

/// <summary>What the dialogs of the program need of the main window.</summary>
public interface IWadToolWindow
{
    /// <summary>Gets the window.</summary>
    Window Window { get; }

    /// <summary>Gets the tree of the destination wad, where the keys of the objects (Delete) work.</summary>
    DependencyObject DestinationTree { get; }

    /// <summary>Gets the preview of the selected object in the 3D view.</summary>
    IObjectPreview ObjectPreview { get; }

    /// <summary>Selects objects in the tree of the destination wad.</summary>
    /// <param name="ids">The ids to select.</param>
    void SelectDestination(IReadOnlyList<IWadObjectId> ids);

    /// <summary>Applies the options that the window reads when it draws (the preview animation, the background).</summary>
    void ApplyOptions();
}

/// <summary>Holds the main window once it exists, so the dialogs of the program can reach it without the window being a dependency of the container.</summary>
public sealed class WadToolWindowSlot
{
    /// <summary>Gets or sets the main window, or <see langword="null"/> before it is built and in a test.</summary>
    public IWadToolWindow? Window { get; set; }

    /// <summary>Gets the owner of the dialogs of the program, the main window; a window without a handle when there is none.</summary>
    public IWindowOwner Owner
        => Window?.Window.GetWin32Window() ?? NoOwner.Instance;

    private sealed class NoOwner : IWindowOwner
    {
        public static NoOwner Instance { get; } = new();

        public nint Handle => 0;
    }
}
