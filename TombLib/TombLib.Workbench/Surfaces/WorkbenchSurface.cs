using System;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Commands.Surface;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombLib.Workbench.Surfaces;

/// <summary>
/// The menus, toolbars and context menus of the workbench as a model: the catalog laid out by the placement of each command,
/// with the shortcut text taken from the key bindings and the title taken from the text provider.
/// </summary>
/// <remarks>
/// The surface follows a rebinding: when <see cref="WorkbenchKeyBindings.BindingsChanged"/> is raised it refreshes every entry,
/// so a shortcut shown in a menu is the shortcut that works. The refresh updates the emitted controls, so it runs on the UI thread:
/// the override store completes its saves on a pool thread, and the surface posts the refresh to the dispatcher it is given. A
/// language switch calls <see cref="RefreshText"/>. The WPF half writes the model as controls (<c>WorkbenchSurfaceEmitter</c>).
/// </remarks>
public sealed class WorkbenchSurface : IDisposable
{
    private readonly WorkbenchKeyBindings _keys;
    private readonly IUiDispatcher? _dispatcher;

    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkbenchSurface"/> class.
    /// </summary>
    /// <param name="host">The command host whose catalog the surface lists.</param>
    /// <param name="keys">The key bindings that give each command its shortcut text.</param>
    /// <param name="text">The translator of titles and menu headers, or <see langword="null"/> for the English text.</param>
    /// <param name="reportFault">Receives an exception the surface contained, or <see langword="null"/> to drop it.</param>
    /// <param name="dispatcher">
    /// The dispatcher of the UI thread that the refresh after a rebinding runs on, or <see langword="null"/> to refresh on the thread
    /// that raised the change.
    /// </param>
    public WorkbenchSurface(
        CommandHost host,
        WorkbenchKeyBindings keys,
        ICommandTextProvider? text = null,
        Action<Exception>? reportFault = null,
        IUiDispatcher? dispatcher = null)
    {
        _keys = keys;
        _dispatcher = dispatcher;

        Surface = new CommandSurface(
            host.Runner,
            new CommandSurfaceHooks
            {
                GetTitle = text is null ? null : text.GetTitle,
                GetMenuTitle = text is null ? null : text.GetMenuTitle,
                GetMenuAccessKey = text is null ? null : text.GetMenuAccessKey,
                GetShortcutText = command => keys.GetDisplayText(command.Id)
            },
            reportFault);

        keys.BindingsChanged += HandleBindingsChanged;
    }

    /// <summary>Gets the model that the emitters write as controls.</summary>
    public CommandSurface Surface { get; }

    /// <summary>
    /// Reads every title and shortcut again, for a language switch. Menu headers need <see cref="Rebuild"/>.
    /// </summary>
    public void RefreshText()
        => Surface.Refresh();

    /// <summary>Lays the menus out again and reads every header, for a language switch that changes the menu names.</summary>
    public void Rebuild()
        => Surface.Rebuild();

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _keys.BindingsChanged -= HandleBindingsChanged;
        Surface.Dispose();
    }

    private void HandleBindingsChanged(object? sender, BindingsChangedEventArgs e)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess())
            Refresh();
        else
            _dispatcher.Post(Refresh);
    }

    private void Refresh()
    {
        if (!_isDisposed)
            Surface.Refresh();
    }
}
