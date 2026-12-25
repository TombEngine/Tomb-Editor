#nullable enable

using System;
using System.Linq;
using System.Windows;
using TombEditor.LevelResources;
using TombEditor.Texturing;
using TombLib.GeometryIO;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.LevelFiles;

/// <summary>The files that the user drags from another program onto a window of the editor.</summary>
internal static class DroppedFiles
{
    private const string LevelExtension = ".prj2";
    private const string OldLevelExtension = ".prj";

    /// <summary>Tells whether the editor can do something with one of the files.</summary>
    /// <param name="drag">What is dragged.</param>
    /// <param name="withModels">Whether the target places models.</param>
    public static bool AreSupported(PointerDragEventArgs drag, bool withModels = false)
        => GetFiles(drag) is { } files && files.Any(file =>
            Wad2.FileExtensions.Matches(file)
            || ImageC.FileExtensions.Matches(file)
            || (withModels && BaseGeometryImporter.FileExtensions.Matches(file))
            || HasExtension(file, OldLevelExtension)
            || HasExtension(file, LevelExtension));

    /// <summary>Opens the first level, the old one before the new one, or adds all wads and textures when no level is among the files.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="drag">What was dropped.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <returns>The number of files that were left alone, or -1 when no files were dropped.</returns>
    public static int Open(Editor editor, PointerDragEventArgs drag, IWindowOwner? owner)
    {
        if (GetFiles(drag) is not { } files)
            return -1;

        if (files.FirstOrDefault(static file => HasExtension(file, OldLevelExtension)) is { } oldLevel)
        {
            new LevelFileDialogs(editor, owner).Import(oldLevel);
            return files.Length - 1;
        }

        if (files.FirstOrDefault(static file => HasExtension(file, LevelExtension)) is { } level)
        {
            new LevelFileDialogs(editor, owner).Open(level);
            return files.Length - 1;
        }

        string[] wads = [.. files.Where(static file => Wad2.FileExtensions.Matches(file))];
        string[] textures = [.. files.Where(static file => ImageC.FileExtensions.Matches(file))];

        editor.Service<LevelWadFiles>().Add(owner, wads.Select(file => editor.Level.Settings.MakeRelative(file, VariableType.LevelDirectory)));
        editor.Service<LevelTextureFiles>().Add(owner, textures.Select(file => editor.Level.Settings.MakeRelative(file, VariableType.LevelDirectory)));

        return files.Length - wads.Length - textures.Length;
    }

    private static string[]? GetFiles(PointerDragEventArgs drag)
        => drag.Data.GetDataPresent(DataFormats.FileDrop) ? (string[])drag.Data.GetData(DataFormats.FileDrop) : null;

    private static bool HasExtension(string file, string extension)
        => file.EndsWith(extension, StringComparison.InvariantCultureIgnoreCase);
}
