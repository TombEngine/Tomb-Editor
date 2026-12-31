#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.Utils;

namespace TombLib.LevelData;

/// <summary>
/// Gives a level another level file and rewrites the paths in its settings that would lose their files by it: the paths of wads, textures, sound catalogs, sample folders, imported geometry
/// and the game are stored relative to the folder of the level file where the editor can.
/// </summary>
/// <remarks>
/// <para>
/// A path is rewritten only when what it names is found from the old folder and is not found from the new one. So a level that is saved into a copy of its whole folder uses the files of that
/// copy, and a path that was missing before stays as it is. Only the folder counts: a path that holds the name of the level goes with the new name, as in a level that keeps its folder.
/// </para>
/// <para>
/// A level that had no file yet has full paths in the places where <see cref="LevelSettings.MakeRelative"/> would have given a relative one. They become relative to the first file; a full path
/// that a person typed stays.
/// </para>
/// <para>
/// The game folder counts as found from the new folder only when the game executable is found too, because a path that only goes up (<c>..\..</c>) leads to a folder from everywhere. The compiled
/// level file may not exist yet, and no compile may land in a folder that nobody chose: its path is rewritten only when it lies in the game folder, with which it goes.
/// </para>
/// </remarks>
public sealed class LevelFileMove
{
    private readonly LevelSettings _settings;
    private readonly string? _oldLevelFile;
    private readonly List<string> _files = [];
    private readonly PathSlot _gameFolder;
    private readonly PathSlot _gameLevelFile;
    private readonly PathSlot[] _slots;

    private LevelFileMove(LevelSettings settings)
    {
        _settings = settings;
        _oldLevelFile = settings.LevelFilePath;
        _gameFolder = new(() => settings.GameDirectory, path => settings.GameDirectory = path, Directory.Exists);
        _gameLevelFile = new(() => settings.GameLevelFilePath, path => settings.GameLevelFilePath = path, File.Exists);
        _slots = [.. GetSlots(settings)];
    }

    /// <summary>
    /// Gets the full paths of the files and folders that the level would not have found from the folder of its new file.
    /// </summary>
    public IReadOnlyList<string> Files => _files;

    /// <summary>
    /// Sets the level file of the settings and rewrites the paths that need it. Nothing is loaded again: the resources in memory are the same files as before.
    /// </summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="levelFile">The full path of the new level file.</param>
    /// <param name="changeGame">
    /// Sets the game folder, the game executable, the script folder and the compiled level file of the new place, for a level that goes to another game with its file. These paths are not
    /// kept then, and the files that the level found over the old game folder are. Without it the level keeps its game.
    /// </param>
    /// <returns>What was rewritten.</returns>
    public static LevelFileMove Apply(LevelSettings settings, string? levelFile, Action<LevelSettings>? changeGame = null)
    {
        var move = new LevelFileMove(settings);
        string? oldFolder = PathC.GetDirectoryNameTry(settings.LevelFilePath);
        string? newFolder = PathC.GetDirectoryNameTry(levelFile);

        settings.LevelFilePath = levelFile;

        if (!string.IsNullOrEmpty(newFolder))
        {
            if (string.IsNullOrEmpty(oldFolder))
            {
                move.StoreRelative();
                changeGame?.Invoke(settings);
            }
            else if (changeGame is not null || !IsSame(oldFolder, newFolder))
            {
                move.KeepFound(Path.Combine(oldFolder, Path.GetFileName(levelFile) ?? string.Empty), levelFile, changeGame);
            }
        }

        return move;
    }

    /// <summary>
    /// Rewrites the paths of wads and sound catalogs that were loaded for a level, and are not in it yet, where they lead to other files since the level got another file.
    /// </summary>
    /// <param name="oldSettings">The settings that the files were loaded with.</param>
    /// <param name="settings">The settings of the level now.</param>
    /// <param name="wads">The wads.</param>
    /// <param name="soundCatalogs">The sound catalogs.</param>
    public static void KeepFiles(LevelSettings oldSettings, LevelSettings settings, IEnumerable<ReferencedWad> wads, IEnumerable<ReferencedSoundCatalog> soundCatalogs)
    {
        foreach (ReferencedWad wad in wads)
            wad.Path = Keep(wad.Path);

        foreach (ReferencedSoundCatalog catalog in soundCatalogs)
            catalog.Path = Keep(catalog.Path);

        string Keep(string path)
            => oldSettings.MakeAbsolute(path) is { } file && !IsSame(file, settings.MakeAbsolute(path)) ? settings.MakeRelative(file, VariableType.LevelDirectory) : path;
    }

    /// <summary>
    /// Gives the settings their old level file and their old paths back, for a level that could not be written.
    /// </summary>
    public void Revert()
    {
        foreach (PathSlot slot in _slots.Append(_gameFolder).Append(_gameLevelFile))
            slot.Set(slot.OldPath);

        _settings.LevelFilePath = _oldLevelFile;
    }

    private static IEnumerable<PathSlot> GetSlots(LevelSettings settings)
    {
        yield return new(() => settings.ScriptDirectory, path => settings.ScriptDirectory = path, Directory.Exists) { BelongsToGame = true };
        yield return new(() => settings.GameExecutableFilePath, path => settings.GameExecutableFilePath = path, File.Exists) { BelongsToGame = true };
        yield return new(() => settings.TenLuaScriptFile, path => settings.TenLuaScriptFile = path, File.Exists) { BelongsToGame = true };
        yield return new(() => settings.FontTextureFilePath, path => settings.FontTextureFilePath = path, File.Exists);
        yield return new(() => settings.SkyTextureFilePath, path => settings.SkyTextureFilePath = path, File.Exists);
        yield return new(() => settings.Tr5ExtraSpritesFilePath, path => settings.Tr5ExtraSpritesFilePath = path, File.Exists);

        foreach (ReferencedWad wad in settings.Wads)
            yield return new(() => wad.Path, path => wad.Path = path, File.Exists);

        foreach (LevelTexture texture in settings.Textures)
        {
            yield return new(() => texture.Path, path => texture.Path = path, File.Exists);
            yield return new(() => texture.BumpPath, path => texture.BumpPath = path, File.Exists);
        }

        foreach (ReferencedSoundCatalog catalog in settings.SoundCatalogs)
            yield return new(() => catalog.Path, path => catalog.Path = path, File.Exists);

        foreach (WadSoundPath soundPath in settings.WadSoundPaths)
            yield return new(() => soundPath.Path, path => soundPath.Path = path, Directory.Exists) { HoldsSamples = true };

        foreach (ImportedGeometry geometry in settings.ImportedGeometries)
            yield return new(() => geometry.Info.Path, path => geometry.Info = geometry.Info with { Path = path }, File.Exists);
    }

    // The first file of a level.
    private void StoreRelative()
    {
        foreach (PathSlot slot in _slots.Prepend(_gameFolder).Append(_gameLevelFile))
        {
            if (slot.OldPath is { Length: > 0 } path && _settings.WasMadeFullForMissingLevelFile(path, out VariableType folder))
                slot.Set(_settings.MakeRelative(path, folder));
        }
    }

    // Another folder. The old file is the new name in the old folder.
    private void KeepFound(string oldFile, string? newFile, Action<LevelSettings>? changeGame)
    {
        _settings.LevelFilePath = oldFile;

        string? oldGameFolder = Resolve(_gameFolder);
        string? oldExecutable = _settings.MakeAbsolute(_settings.GameExecutableFilePath);
        string? oldGameLevelFile = Resolve(_gameLevelFile);
        string?[] oldPaths = [.. _slots.Select(Resolve)];

        _settings.LevelFilePath = newFile;

        // The other paths can start with the game folder, so it comes first.
        if (changeGame is not null)
            changeGame(_settings);
        else
            KeepGame(oldGameFolder, oldExecutable, oldGameLevelFile);

        for (int i = 0; i < _slots.Length; i++)
        {
            PathSlot slot = _slots[i];

            // The new game may have set it.
            if (slot.Get() != slot.OldPath || oldPaths[i] is not { } oldPath || !slot.Exists(oldPath))
                continue;

            if (changeGame is not null && slot.BelongsToGame && StartsInGame(slot.OldPath))
                continue;

            if (Resolve(slot) is var newPath && !IsSame(oldPath, newPath) && !IsFound(slot, newPath, oldPath))
                Rewrite(slot, oldPath);
        }
    }

    private void KeepGame(string? oldFolder, string? oldExecutable, string? oldLevelFile)
    {
        string? newFolder = Resolve(_gameFolder);
        bool isMoved = oldFolder is not null && Directory.Exists(oldFolder) && !IsSame(oldFolder, newFolder)
            && (!Directory.Exists(newFolder) || (File.Exists(oldExecutable) && !File.Exists(_settings.MakeAbsolute(_settings.GameExecutableFilePath))));

        if (isMoved && oldFolder is not null)
            Rewrite(_gameFolder, oldFolder);

        KeepGameLevelFile(oldLevelFile, oldFolder, isMoved);
    }

    private void KeepGameLevelFile(string? oldFile, string? oldGameFolder, bool gameMoved)
    {
        string? newFile = Resolve(_gameLevelFile);

        if (oldFile is null || oldGameFolder is null || IsSame(oldFile, newFile) || !oldFile.StartsWith(Path.TrimEndingDirectorySeparator(oldGameFolder) + LevelSettings.Dir, StringComparison.OrdinalIgnoreCase))
            return;

        if (Directory.Exists(PathC.GetDirectoryNameTry(oldFile)) && (gameMoved || !Directory.Exists(PathC.GetDirectoryNameTry(newFile))))
            Rewrite(_gameLevelFile, oldFile);
    }

    // A folder of samples can be the folder of the level itself, or lie above it, and then there is always one at the new place.
    private static bool IsFound(PathSlot slot, string? newPath, string oldPath)
        => slot.Exists(newPath) && (!slot.HoldsSamples || HasSamples(newPath) || !HasSamples(oldPath));

    private static bool HasSamples(string? folder)
    {
        try
        {
            return folder is not null && Directory.EnumerateFiles(folder, "*.wav").Any();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool StartsInGame(string? path)
        => path is not null && (path.StartsWith(LevelSettings.VariableCreate(VariableType.ScriptDirectory), StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(LevelSettings.VariableCreate(VariableType.GameDirectory), StringComparison.OrdinalIgnoreCase));

    private static bool IsSame(string? first, string? second)
        => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    private string? Resolve(PathSlot slot)
        => _settings.MakeAbsolute(slot.Get());

    private void Rewrite(PathSlot slot, string fullPath)
    {
        // The name of the level stays a variable.
        string name = Path.GetFileName(slot.OldPath) ?? string.Empty;
        string path = name.Contains(LevelSettings.VariableCreate(VariableType.LevelName), StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(fullPath) is { } folder
            ? _settings.MakeRelative(folder, VariableType.LevelDirectory) + LevelSettings.Dir + name
            : _settings.MakeRelative(fullPath, VariableType.LevelDirectory);

        _files.Add(fullPath);
        slot.Set(path);
    }

    // One path of the settings, with its value from before the move.
    private sealed record PathSlot(Func<string?> Get, Action<string?> Set, Func<string?, bool> Exists)
    {
        public string? OldPath { get; } = Get();

        public bool HoldsSamples { get; init; }

        /// <summary>
        /// Gets a value that tells whether the file is a part of the game: a level that goes to another game uses the file of that game, which may be made after the level got there.
        /// </summary>
        public bool BelongsToGame { get; init; }
    }
}
