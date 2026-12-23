#nullable enable

using NLog;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using TombEditor.Commands.LevelFiles;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.BatchBuild;

/// <summary>
/// Builds the levels of a batch list with the level editor's own loader and compiler. It opens the level project the way <see cref="EditorActions.OpenLevel"/> does and compiles it the way
/// <see cref="EditorActions.BuildLevel"/> does, except that it shows no window, and puts the level in the editor because the sound assignment reads the level of the editor.
/// </summary>
public sealed class EditorLevelBuilder : IBatchLevelBuilder
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private readonly Editor _editor;

    /// <summary>
    /// Creates a builder.
    /// </summary>
    /// <param name="editor">The editor whose level is replaced by each level that is built.</param>
    public EditorLevelBuilder(Editor editor)
        => _editor = editor;

    /// <inheritdoc/>
    public BatchLevelResult Build(string prj2Path, string? outputFolder, IProgressReporter progress, CancellationToken cancellationToken)
    {
        if (!File.Exists(prj2Path))
            return BatchLevelResult.Failed(BatchFailure.FileMissing, "The file '" + prj2Path + "' does not exist.");

        Level level;

        try
        {
            level = Prj2Loader.LoadFromPrj2(prj2Path, progress, cancellationToken, new Prj2Loader.Settings());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            Logger.Error(exception, "Unable to open \"" + prj2Path + "\"");

            return BatchLevelResult.Failed(BatchFailure.OpenFailed, "The level project could not be opened: " + exception.Message);
        }

        if (level.Settings.SoundSystem != SoundSystem.Xml)
            return BatchLevelResult.Failed(BatchFailure.UnsupportedProject, "This project is not compatible with this Tomb Editor version. Open and save it in version 1.3.15 or earlier first.");

        if (LevelFileServices.GetIncompatibility(level) is { } reason)
            return BatchLevelResult.Failed(BatchFailure.UnsupportedProject, reason);

        if (level.Settings.HasUnknownData)
            progress.ReportWarn("This project was created in a newer version of Tomb Editor. Some data was lost.");

        if (level.HasDamagedData)
            progress.ReportWarn("Parts of this project are damaged and could not be read. They are missing from the compiled level.");

        foreach (var wad in level.Settings.Wads.Where(static wad => wad.Wad?.HasDamagedData ?? false))
            progress.ReportWarn("Parts of the wad '" + wad.Path + "' are damaged and could not be read. They are missing from the compiled level.");

        _editor.Level = level;

        if (CheckResources(level.Settings) is { } missing)
            return missing;

        string fileName = ResolveOutputFile(level.Settings, outputFolder);

        if (string.IsNullOrEmpty(Path.GetExtension(fileName)))
            return BatchLevelResult.Failed(BatchFailure.InvalidOutput, "The file name of the compiled level has no extension: '" + fileName + "'.");

        try
        {
            _ = Directory.CreateDirectory(PathC.GetDirectoryNameTry(fileName));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return BatchLevelResult.Failed(BatchFailure.InvalidOutput, "The folder of the compiled level cannot be made: " + exception.Message);
        }

        try
        {
            foreach (string line in EditorActions.PrepareSettingsForBuild(level.Settings).Split('\n', StringSplitOptions.RemoveEmptyEntries))
                progress.ReportInfo(line);

            _ = EditorActions.CompileLevel(level, fileName, progress, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            Logger.Error(exception, "Unable to compile \"" + prj2Path + "\"");

            string message = exception.Message;

            if (exception.InnerException is not null)
                message += " : " + exception.InnerException.Message;

            return BatchLevelResult.Failed(BatchFailure.CompileFailed, message);
        }
        finally
        {
            // Compacts the memory between the levels of a long list.
            GC.Collect();
        }

        return BatchLevelResult.Succeeded(fileName);
    }

    // The compiler cannot work without a wad, and the check of the level editor only looked at wads that failed to load, so that a project with no wad reached the compiler.
    private static BatchLevelResult? CheckResources(LevelSettings settings)
    {
        if (settings.Wads.Count == 0)
            return BatchLevelResult.Failed(BatchFailure.NoWad, "The level project has no wad. A wad must be loaded to compile the level.");

        foreach (ReferencedWad wad in settings.Wads)
        {
            if (wad.Wad is null)
                return BatchLevelResult.Failed(BatchFailure.WadMissing, "The wad '" + settings.MakeAbsolute(wad.Path) + "' could not be loaded.");
        }

        foreach (LevelTexture texture in settings.Textures)
        {
            if (!texture.IsAvailable)
                return BatchLevelResult.Failed(BatchFailure.TextureMissing, "The texture '" + settings.MakeAbsolute(texture.Path) + "' could not be loaded.");
        }

        return null;
    }

    // A custom folder keeps the file name that the level project names.
    private static string ResolveOutputFile(LevelSettings settings, string? outputFolder)
    {
        string fileName = settings.MakeAbsolute(settings.GameLevelFilePath);

        return string.IsNullOrEmpty(outputFolder) ? fileName : Path.Combine(outputFolder, Path.GetFileName(fileName));
    }
}
