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

    /// <summary>What the id of a panel ends with in a layout that hides it only because its extension does not run.</summary>
    public const string WaitingMark = "#waiting";

    private readonly Func<string?, ExtensionContent> _createContent;

    private ExtensionContent? _content;
    private volatile bool _isShown;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionPanelEntry"/> class.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="panel">The panel.</param>
    /// <param name="createContent">Makes the place of a content for the folder of a project, or for <see langword="null"/>.</param>
    internal ExtensionPanelEntry(ExtensionManifest extension, ExtensionPanel panel, Func<string?, ExtensionContent> createContent)
    {
        Extension = extension;
        Panel = panel;
        _createContent = createContent;
        Id = $"{IdPrefix}{extension.Id}/{panel.Name}";
    }

    /// <summary>Raised on the UI thread after <see cref="IsShown"/> changed.</summary>
    public event Action? IsShownChanged;

    /// <summary>Gets the extension.</summary>
    public ExtensionManifest Extension { get; }

    /// <summary>Gets what the extension says about the panel.</summary>
    public ExtensionPanel Panel { get; }

    /// <summary>Gets the content of a program that shows the panel once. It is the same one as long as the program runs.</summary>
    public ExtensionContent Content => _content ??= _createContent(null);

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

    /// <summary>
    /// Takes the mark off the id of a panel.
    /// </summary>
    /// <param name="id">The id in a layout.</param>
    /// <returns>The id without <see cref="WaitingMark"/>.</returns>
    public static string RemoveMark(string id)
        => id.EndsWith(WaitingMark, StringComparison.Ordinal) ? id[..^WaitingMark.Length] : id;

    /// <summary>
    /// Makes another content, for a program that shows the panel once for each open project. Whoever asks for it ends it with the project (<see cref="ExtensionContent.End"/>).
    /// </summary>
    /// <param name="projectFolder">The folder of the project.</param>
    /// <returns>The place of the content, which is empty until it is needed.</returns>
    public ExtensionContent CreateContent(string projectFolder)
        => _createContent(projectFolder);
}
