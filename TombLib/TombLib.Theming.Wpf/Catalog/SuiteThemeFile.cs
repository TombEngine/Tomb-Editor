using System;
using System.Collections.Generic;
using System.IO;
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
/// Reads and writes the shared file of the suite theme: a small JSON object that the applications of one folder share.
/// </summary>
/// <remarks>
/// The file is <c>{ "theme": "&lt;id&gt;", "base": "&lt;DarkUI id&gt;", "apps": { "TombEditor": true, ... } }</c>. A write reads the file, changes its own
/// members and keeps every other member, writes a file beside it and moves that over the old one, so another application never reads half a file. A
/// file that another application holds open is tried again a few times.
/// </remarks>
internal static class SuiteThemeFile
{
    private const string ThemeMember = "theme";
    private const string BaseMember = "base";
    private const string AppsMember = "apps";
    private const int Attempts = 4;

    private static readonly JsonSerializerOptions s_writeOptions = new() { WriteIndented = true };

    /// <summary>
    /// Reads the file.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>What the file holds; <see cref="SuiteThemeState.Empty"/> when it does not exist.</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    /// <exception cref="JsonException">The file is not a JSON object.</exception>
    public static SuiteThemeState Read(string path)
    {
        if (ReadObject(path) is not { } root)
            return SuiteThemeState.Empty;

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
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                WriteOnce(path, appName, usesSuiteTheme, themeId, baseId);

                return;
            }
            catch (IOException) when (attempt < Attempts)
            {
                // Another application of the suite writes or reads the file at this moment.
                Thread.Sleep(25 * attempt);
            }
        }
    }

    private static void WriteOnce(string path, string appName, bool usesSuiteTheme, string? themeId, string? baseId)
    {
        JsonObject root;

        try
        {
            root = ReadObject(path) ?? [];
        }
        catch (JsonException)
        {
            // A file that is not valid JSON is written anew.
            root = [];
        }

        if (themeId is not null)
        {
            root[ThemeMember] = themeId;
            root[BaseMember] = baseId;
        }

        if (root[AppsMember] is not JsonObject apps)
        {
            apps = [];
            root[AppsMember] = apps;
        }

        apps[appName] = usesSuiteTheme;

        string folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        string temporary = Path.Combine(folder, Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");

        Directory.CreateDirectory(folder);
        File.WriteAllText(temporary, root.ToJsonString(s_writeOptions));

        try
        {
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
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

        return JsonNode.Parse(text) as JsonObject ?? throw new JsonException("The suite theme file does not hold a JSON object.");
    }

    private static string? GetString(JsonObject root, string member)
        => root[member] is JsonValue value && value.TryGetValue(out string? text) && !string.IsNullOrWhiteSpace(text) ? text : null;
}
