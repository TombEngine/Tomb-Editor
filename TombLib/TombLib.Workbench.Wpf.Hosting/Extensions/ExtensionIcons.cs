using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombLib.Extensions.Hosting;
using TombLib.Icons;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Loads the icons of the commands and of the status bar items of the extensions from their folders.
/// </summary>
/// <param name="commands">The commands of the extensions.</param>
/// <param name="logger">Takes the icons that could not be read.</param>
public sealed class ExtensionIcons(ExtensionCommands commands, ILogger<ExtensionIcons>? logger = null)
{
    private readonly Dictionary<string, ImageSource?> _icons = new(StringComparer.Ordinal);

    /// <summary>Gets the icon of the buttons whose command has none.</summary>
    public static ImageSource Default => IconSources.LoadLive("Misc/ide-plugins");

    /// <summary>
    /// Finds the icon of a command.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The icon, or <see langword="null"/> when the command has none or its file cannot be read, which is logged.</returns>
    public ImageSource? Find(string commandId)
        => commands.Find(commandId) is { Command.Icon: { } file } entry ? Find(entry.Extension, file) : null;

    /// <summary>
    /// Finds an icon in the folder of an extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="file">The path of the file in the folder.</param>
    /// <returns>The icon, or <see langword="null"/> when the file cannot be read, which is logged once.</returns>
    public ImageSource? Find(RunningExtension extension, string file)
    {
        string path = Path.Combine(extension.Folder, file);

        if (!_icons.TryGetValue(path, out ImageSource? icon))
            _icons.Add(path, icon = Load(path));

        return icon;
    }

    private BitmapFrame? Load(string file)
    {
        try
        {
            using FileStream stream = File.OpenRead(file);

            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            frame.Freeze();

            return frame;
        }
        catch (Exception exception)
        {
            // Each kind of damage has an exception of its own, and the menus are made while the program starts.
            logger?.LogWarning(exception, "The icon {File} of an extension could not be read.", file);

            return null;
        }
    }
}
