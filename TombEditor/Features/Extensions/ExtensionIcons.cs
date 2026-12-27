#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombEditor.ExtensionHosting;
using TombLib.Icons;

namespace TombEditor.Features.Extensions;

/// <summary>
/// Loads the icons of the commands of the extensions from their folders.
/// </summary>
/// <param name="commands">The commands of the extensions.</param>
public sealed class ExtensionIcons(ExtensionCommands commands)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly Dictionary<string, ImageSource?> _icons = new(StringComparer.Ordinal);

    /// <summary>Gets the icon of the buttons whose command has none.</summary>
    public static ImageSource Default => IconSources.LoadLive("Misc/ide-plugins");

    /// <summary>
    /// Finds the icon of a command.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The icon, or <see langword="null"/> when the command has none or its file cannot be read, which is logged.</returns>
    public ImageSource? Find(string commandId)
    {
        if (!_icons.TryGetValue(commandId, out ImageSource? icon))
            _icons.Add(commandId, icon = commands.Find(commandId) is { Command.Icon: { } file } entry ? Load(Path.Combine(entry.Extension.Folder, file)) : null);

        return icon;
    }

    private static BitmapFrame? Load(string file)
    {
        try
        {
            using FileStream stream = File.OpenRead(file);

            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            frame.Freeze();

            return frame;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            s_logger.Warn(exception, "The icon {0} of an extension could not be read.", file);

            return null;
        }
    }
}
