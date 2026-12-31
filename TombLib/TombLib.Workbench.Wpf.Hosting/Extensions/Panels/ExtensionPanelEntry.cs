using System;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// A panel of an extension in the program.
/// </summary>
public sealed class ExtensionPanelEntry
{
    /// <summary>What the ids of all panels of extensions begin with. No panel of a program begins so.</summary>
    public const string IdPrefix = "ext:";

    private volatile bool _isShown;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionPanelEntry"/> class.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="panel">The panel.</param>
    /// <param name="content">The place of its content.</param>
    internal ExtensionPanelEntry(ExtensionManifest extension, ExtensionPanel panel, ExtensionContent content)
    {
        Extension = extension;
        Panel = panel;
        Content = content;
        Id = $"{IdPrefix}{extension.Id}/{panel.Name}";
    }

    /// <summary>Raised on the UI thread after <see cref="IsShown"/> changed.</summary>
    public event Action? IsShownChanged;

    /// <summary>Gets the extension.</summary>
    public ExtensionManifest Extension { get; }

    /// <summary>Gets what the extension says about the panel.</summary>
    public ExtensionPanel Panel { get; }

    /// <summary>Gets the content, which is the same one as long as the program runs.</summary>
    public ExtensionContent Content { get; }

    /// <summary>Gets the id under which the program keeps the place of the panel.</summary>
    public string Id { get; }

    /// <summary>Gets the name of the command that shows and hides the panel. It has a dot, so it is no name of another command.</summary>
    public string CommandName => $"panel.{Panel.Name}";

    /// <summary>Gets the id of that command in the program.</summary>
    public string CommandId => ExtensionCommands.GetId(Extension, CommandName);

    /// <summary>Gets whether the panel is shown. It is read on any thread, and the surface that shows the panel sets it.</summary>
    public bool IsShown
    {
        get => _isShown;
        set
        {
            if (_isShown == value)
                return;

            _isShown = value;
            IsShownChanged?.Invoke();
        }
    }
}
