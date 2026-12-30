#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TombLib.GeometryIO;

/// <summary>
/// Tells which files an export of a model has written.
/// </summary>
public static class ExportedFiles
{
    /// <summary>
    /// Lists the files of an export that has ended: the model, then the file with its materials or its data that the format keeps beside it, then the pictures.
    /// </summary>
    /// <param name="path">The full path of the model.</param>
    /// <param name="pictures">The pictures that were written for it.</param>
    /// <returns>The full paths.</returns>
    public static IReadOnlyList<string> List(string path, IEnumerable<string> pictures)
        => [path, .. GetCompanions(path), .. pictures];

    private static IEnumerable<string> GetCompanions(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".obj" => [Path.ChangeExtension(path, ".mtl")],
        ".gltf" => GetBuffers(path),
        _ => []
    };

    // The library that writes the format chooses the name of the file with the data, and the model names it.
    private static string[] GetBuffers(string path)
    {
        using FileStream file = File.OpenRead(path);
        using JsonDocument document = JsonDocument.Parse(file);

        if (!document.RootElement.TryGetProperty("buffers", out JsonElement buffers))
            return [];

        string folder = Path.GetDirectoryName(path) ?? string.Empty;

        return
        [
            .. buffers.EnumerateArray()
                .Select(static buffer => buffer.TryGetProperty("uri", out JsonElement uri) ? uri.GetString() : null)
                .Where(static uri => !string.IsNullOrEmpty(uri) && !uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                .Select(uri => Path.Combine(folder, Uri.UnescapeDataString(uri!)))
        ];
    }
}
