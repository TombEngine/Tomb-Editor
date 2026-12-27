using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads the description file of an extension (<see cref="FileName"/>).
/// </summary>
public static class ExtensionManifestReader
{
    /// <summary>The name of the description file in the folder of an extension.</summary>
    public const string FileName = "extension.json";

    private static readonly JsonDocumentOptions s_options = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <summary>
    /// Reads the description file.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <returns>What the file says.</returns>
    /// <exception cref="InvalidDataException">The file cannot be used; the message tells the user why.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    public static ExtensionManifest Read(string file)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(file), s_options);

            return Read(document.RootElement);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{FileName} is damaged: {exception.Message}", exception);
        }
    }

    /// <summary>
    /// Tells whether a text can name an extension or one of its commands: letters and digits of ASCII, <c>-</c> and <c>_</c>.
    /// </summary>
    /// <param name="name">The text.</param>
    /// <returns><see langword="true"/> when it can.</returns>
    public static bool IsValidName(string name)
        => name.Length > 0 && name.All(static character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private static ExtensionManifest Read(JsonElement root)
    {
        if (root.ValueKind is not JsonValueKind.Object)
            throw new InvalidDataException($"{FileName} holds no description of an extension.");

        string id = Require(root, "id");
        string assembly = Require(root, "assembly");

        if (!id.Split('.').All(IsValidName))
            throw new InvalidDataException($"The id \"{id}\" in {FileName} may hold only letters, digits, \"-\", \"_\" and dots between them.");

        // The DLL lies in the folder of the extension, so a path is a mistake.
        if (assembly.AsSpan().IndexOfAny('/', '\\', ':') >= 0)
            throw new InvalidDataException($"\"assembly\" in {FileName} is the name of a file and no path.");

        return new(id, Require(root, "name"), Require(root, "version"), Find(root, "author"), Find(root, "description"), assembly);
    }

    private static string Require(JsonElement root, string property)
        => Find(root, property) is { Length: > 0 } value ? value : throw new InvalidDataException($"\"{property}\" is missing in {FileName}.");

    private static string Find(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out JsonElement value))
            return string.Empty;

        return value.ValueKind is JsonValueKind.String
            ? value.GetString()!.Trim()
            : throw new InvalidDataException($"\"{property}\" in {FileName} is no text.");
    }
}
