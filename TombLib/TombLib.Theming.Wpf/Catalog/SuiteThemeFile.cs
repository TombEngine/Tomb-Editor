using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;

namespace TombLib.Theming.Wpf;

/// <summary>
/// What the shared file of the suite theme holds (see <see cref="SuiteThemeOptions"/>).
/// </summary>
/// <param name="ThemeId">The id of the shared theme, or <see langword="null"/> when no application has written one yet.</param>
/// <param name="BaseId">The id of the DarkUI theme that an application shows when it does not have the shared theme, or <see langword="null"/>.</param>
/// <param name="Apps">Whether each application uses the shared theme, by its name; an application that is not listed has not decided yet.</param>
internal sealed record SuiteThemeState(string? ThemeId, string? BaseId, IReadOnlyDictionary<string, bool> Apps)
{
    /// <summary>
    /// Gets the state of a file that does not exist.
    /// </summary>
    public static SuiteThemeState Empty { get; } = new(null, null, new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase));
}

/// <summary>
/// What an application writes into the shared file.
/// </summary>
/// <param name="UsesSuiteTheme">Whether the application uses the shared theme.</param>
/// <param name="ThemeId">The new shared theme, or <see langword="null"/> to keep the one that the file holds.</param>
/// <param name="BaseId">The DarkUI base of <paramref name="ThemeId"/>; written with it.</param>
internal sealed record SuiteThemeChange(bool UsesSuiteTheme, string? ThemeId = null, string? BaseId = null);

/// <summary>
/// Reads and writes the shared file of the suite theme: a small JSON object that the applications of one folder share.
/// </summary>
/// <remarks>
/// The file is <c>{ "theme": "&lt;id&gt;", "base": "&lt;DarkUI id&gt;", "apps": { "TombEditor": true, ... } }</c>. A write holds the lock file beside it
/// (<c>SuiteTheme.json.lock</c>) while it reads the file, changes its own members, keeps every other member, writes a file beside it and moves that over the
/// old one: two applications that write at once both keep their change, and a reader never sees half a file. A file that is not a JSON object, or that names a
/// member twice, reads as invalid and is written anew.
/// </remarks>
internal static class SuiteThemeFile
{
    private const string ThemeMember = "theme";
    private const string BaseMember = "base";
    private const string AppsMember = "apps";
    private const int WriteAttempts = 4;
    private const int LockAttempts = 8;

    private static readonly JsonSerializerOptions s_writeOptions = new() { WriteIndented = true };
    private static readonly JsonDocumentOptions s_readOptions = new() { AllowDuplicateProperties = false };

    /// <summary>
    /// Reads the file.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>What the file holds; <see cref="SuiteThemeState.Empty"/> when it does not exist.</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    /// <exception cref="JsonException">The file is not a JSON object, or it names a member twice.</exception>
    public static SuiteThemeState Read(string path)
        => ReadObject(path) is { } root ? ToState(root) : SuiteThemeState.Empty;

    /// <summary>
    /// Writes whether an application uses the shared theme, and the shared theme when it gives one.
    /// </summary>
    /// <param name="path">The file; its folder is created.</param>
    /// <param name="appName">The name of the application.</param>
    /// <param name="usesSuiteTheme">Whether the application uses the shared theme.</param>
    /// <param name="themeId">The new shared theme, or <see langword="null"/> to keep the one that the file holds.</param>
    /// <param name="baseId">The DarkUI base of <paramref name="themeId"/>; written with it.</param>
    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be written.</exception>
    public static void Write(string path, string appName, bool usesSuiteTheme, string? themeId, string? baseId)
        => Update(path, appName, _ => new SuiteThemeChange(usesSuiteTheme, themeId, baseId));

    /// <summary>
    /// Reads the file, decides what to write from what it holds, and writes that, all under the lock, so no other application writes in between.
    /// </summary>
    /// <param name="path">The file; its folder is created.</param>
    /// <param name="appName">The name of the application.</param>
    /// <param name="decide">Gives the change for what the file holds, or <see langword="null"/> to write nothing.</param>
    /// <returns>What the file holds afterwards.</returns>
    /// <exception cref="IOException">The file cannot be written, or another application holds the lock too long.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be written.</exception>
    public static SuiteThemeState Update(string path, string appName, Func<SuiteThemeState, SuiteThemeChange?> decide)
    {
        string fullPath = Path.GetFullPath(path);
        string folder = Path.GetDirectoryName(fullPath) ?? ".";

        Directory.CreateDirectory(folder);

        using FileStream fileLock = AcquireLock(fullPath + ".lock");

        JsonObject root = TryReadObject(fullPath) ?? [];

        if (decide(ToState(root)) is not { } change)
            return ToState(root);

        if (change.ThemeId is not null)
        {
            root[ThemeMember] = change.ThemeId;
            root[BaseMember] = change.BaseId;
        }

        if (root[AppsMember] is not JsonObject apps)
        {
            apps = [];
            root[AppsMember] = apps;
        }

        // The name is written as the application gives it; a key that differs only in case is replaced.
        foreach (string key in apps.Select(static app => app.Key).Where(key => string.Equals(key, appName, StringComparison.OrdinalIgnoreCase)).ToList())
            apps.Remove(key);

        apps[appName] = change.UsesSuiteTheme;

        WriteAtomically(fullPath, root.ToJsonString(s_writeOptions));

        return ToState(root);
    }

    // The lock file is deleted when it is closed. A folder that cannot hold it fails at once; a lock that another application holds is tried again briefly.
    private static FileStream AcquireLock(string lockPath)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            }
            catch (UnauthorizedAccessException) when (attempt < LockAttempts && File.Exists(lockPath))
            {
                // The lock of another application is being deleted.
                Thread.Sleep(10 << Math.Min(attempt, 5));
            }
            catch (IOException) when (attempt < LockAttempts)
            {
                // Another application of the suite holds the lock.
                Thread.Sleep(10 << Math.Min(attempt, 5));
            }
        }
    }

    // A virus scanner may hold the new file or the target for a moment, so the write and the move are tried again; the file beside the target never stays.
    private static void WriteAtomically(string path, string text)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";

        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.WriteAllText(temporary, text);
                File.Move(temporary, path, overwrite: true);

                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && attempt < WriteAttempts)
            {
                Thread.Sleep(25 * attempt);
            }
            finally
            {
                TryDelete(temporary);
            }
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A file that cannot be deleted now is a stray .tmp beside the shared file; it is never read.
        }
    }

    // A file that cannot be used as it is (not JSON, not an object, a member named twice) is written anew.
    private static JsonObject? TryReadObject(string path)
    {
        try
        {
            return ReadObject(path);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            return null;
        }
    }

    private static JsonObject? ReadObject(string path)
    {
        if (!File.Exists(path))
            return null;

        string text;

        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var reader = new StreamReader(stream))
            text = reader.ReadToEnd();

        if (string.IsNullOrWhiteSpace(text))
            return null;

        return JsonNode.Parse(text, documentOptions: s_readOptions) as JsonObject ?? throw new JsonException("The suite theme file does not hold a JSON object.");
    }

    private static SuiteThemeState ToState(JsonObject root)
    {
        var apps = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        if (root[AppsMember] is JsonObject appsObject)
        {
            foreach (KeyValuePair<string, JsonNode?> app in appsObject)
            {
                if (app.Value is JsonValue value && value.TryGetValue(out bool uses))
                    apps[app.Key] = uses;
            }
        }

        return new SuiteThemeState(GetString(root, ThemeMember), GetString(root, BaseMember), apps);
    }

    private static string? GetString(JsonObject root, string member)
        => root[member] is JsonValue value && value.TryGetValue(out string? text) && !string.IsNullOrWhiteSpace(text) ? text : null;
}
