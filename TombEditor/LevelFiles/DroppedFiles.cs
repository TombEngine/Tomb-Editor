#nullable enable

using System;
using System.Linq;
using System.Windows;
using TombEditor.LevelResources;
using TombEditor.Sessions;
using TombEditor.Texturing;
using TombLib.GeometryIO;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.LevelFiles;

/// <summary>The files that the user drags from another program onto a window of the editor.</summary>
/// <param name="dialogs">Opens the level files.</param>
/// <param name="session">The session of the open level, whose folder the paths are relative to.</param>
/// <param name="wads">The wads of the open level.</param>
/// <param name="textures">The textures of the open level.</param>
internal sealed class DroppedFiles(LevelFileDialogs dialogs, ICurrent<LevelSession> session, ICurrent<LevelWadFiles> wads, ICurrent<LevelTextureFiles> textures)
{
    private const string LevelExtension = ".prj2";
    private const string OldLevelExtension = ".prj";

    /// <summary>Tells whether the editor can do something with one of the files.</summary>
    /// <param name="drag">What is dragged.</param>
    /// <param name="withModels">Whether the target places models.</param>
    public static bool AreSupported(PointerDragEventArgs drag, bool withModels = false)
        => GetFiles(drag) is { } files && files.Any(file => IsOwnKind(file, withModels));

    /// <summary>Tells whether the editor opens a file itself.</summary>
    /// <param name="file">The name of the file, or only its end.</param>
    /// <param name="withModels">Whether the target places models.</param>
    public static bool IsOwnKind(string file, bool withModels)
        => Wad2.FileExtensions.Matches(file)
            || ImageC.FileExtensions.Matches(file)
            || (withModels && BaseGeometryImporter.FileExtensions.Matches(file))
            || HasExtension(file, OldLevelExtension)
            || HasExtension(file, LevelExtension);

    /// <summary>Opens the first level, the old one before the new one, or adds all wads and textures when no level is among the files.</summary>
    /// <param name="drag">What was dropped.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <returns>The number of files that were left alone, or -1 when no files were dropped.</returns>
    public int Open(PointerDragEventArgs drag, IWindowOwner? owner)
    {
        if (GetFiles(drag) is not { } files)
            return -1;

        if (files.FirstOrDefault(static file => HasExtension(file, OldLevelExtension)) is { } oldLevel)
        {
            dialogs.Import(owner, oldLevel);
            return files.Length - 1;
        }

        if (files.FirstOrDefault(static file => HasExtension(file, LevelExtension)) is { } level)
        {
            dialogs.Open(owner, level);
            return files.Length - 1;
        }

        string[] wadFiles = [.. files.Where(static file => Wad2.FileExtensions.Matches(file))];
        string[] textureFiles = [.. files.Where(static file => ImageC.FileExtensions.Matches(file))];

        wads.Value.Add(owner, wadFiles.Select(MakeRelative));
        textures.Value.Add(owner, textureFiles.Select(MakeRelative));

        return files.Length - wadFiles.Length - textureFiles.Length;
    }

    private string MakeRelative(string file)
        => session.Value.Level.Settings.MakeRelative(file, VariableType.LevelDirectory);

    /// <summary>Gets the files that are dragged.</summary>
    /// <param name="drag">What is dragged.</param>
    /// <returns>The full paths, or <see langword="null"/> when no files are dragged.</returns>
    public static string[]? GetFiles(PointerDragEventArgs drag)
        => drag.Data.GetDataPresent(DataFormats.FileDrop) ? (string[])drag.Data.GetData(DataFormats.FileDrop) : null;

    private static bool HasExtension(string file, string extension)
        => file.EndsWith(extension, StringComparison.InvariantCultureIgnoreCase);
}
