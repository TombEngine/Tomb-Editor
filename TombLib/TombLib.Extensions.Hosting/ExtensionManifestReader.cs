using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Reads the description file of an extension (<see cref="FileName"/>). One extension can serve several programs, and the file names a DLL for each:
/// <c>"programs": { "TombEditor": "Backup.TombEditor.dll", "WadTool": "Backup.WadTool.dll" }</c>. The same DLL may stand at several.
/// </summary>
/// <remarks>
/// Extensions can work with each other. The giver names a small DLL that holds only the interfaces and records that both sides know, <c>"shares": "Someone.Exporter.Shared.dll"</c>, and offers
/// its objects with <see cref="IExtensionRegistration.Share{T}"/>. The user names the giver, <c>"uses": [ { "id": "Someone.Exporter", "version": "1.2", "optional": true } ]</c>, and gets the
/// objects by its constructor. The version is that of the giver in its description file: the same major version fits, from the minor version on that is asked for. So the author of a giver
/// raises the major version when a change of the shared DLL breaks those that use it. An extension that also works without the giver says <c>"optional": true</c> and keeps a copy of the shared
/// DLL in its own folder, which is used while the giver does not run.
/// What else the file holds is ignored, because a later version of the program can know more of it.
/// </remarks>
public static class ExtensionManifestReader
{
    /// <summary>The name of the description file in the folder of an extension.</summary>
    public const string FileName = "extension.json";

    // The names of all programs of the suite, so that each of them can tell a program that it is not from one that does not exist.
    private static readonly string[] s_programs = ["TombEditor", "WadTool", "SoundTool", "TombIDE"];

    private static readonly Dictionary<string, string> s_programNames = new() { ["TombEditor"] = "Tomb Editor" };

    private static readonly JsonDocumentOptions s_options = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <summary>
    /// Reads the description file.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="programId">The name of the program in the file.</param>
    /// <returns>What the file says, or <see langword="null"/> when the extension has nothing for the program.</returns>
    /// <exception cref="InvalidDataException">The file cannot be used; the message tells the user why.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    public static ExtensionManifest? Read(string file, string programId)
    {
        try
        {
            // From a stream, which may begin with the mark that some editors put before UTF-8.
            using FileStream stream = File.OpenRead(file);
            using JsonDocument document = JsonDocument.Parse(stream, s_options);

            return Read(document.RootElement, programId, s_programs);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw CreateDamaged(exception);
        }
    }

    /// <summary>
    /// Reads what a description file says to all of its programs.
    /// </summary>
    /// <param name="stream">The file.</param>
    /// <param name="ownProgramId">The name of the program that runs, in the file.</param>
    /// <returns>What it says, by the names of the programs in the file. There is at least one.</returns>
    /// <exception cref="InvalidDataException">The file cannot be used; the message tells the user why.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public static IReadOnlyDictionary<string, ExtensionManifest> ReadAll(Stream stream, string ownProgramId)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(stream, s_options);

            string[] programs = [.. s_programs.Append(ownProgramId).Distinct()];
            var manifests = new Dictionary<string, ExtensionManifest>();

            foreach (string program in programs)
            {
                if (Read(document.RootElement, program, programs) is { } manifest)
                    manifests.Add(program, manifest);
            }

            return manifests;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw CreateDamaged(exception);
        }
    }

    /// <summary>
    /// Reads the description file of an extension that is in the folder already. Each program reads it for itself, so a mistake that concerns one of them does not keep the extension from running in another.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="ownProgramId">The name of the program that runs, in the file.</param>
    /// <returns>What the file says to the first program that can use it, or <see langword="null"/> when none can.</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    internal static ExtensionManifest? ReadForAny(string file, string ownProgramId)
    {
        foreach (string program in s_programs.Prepend(ownProgramId))
        {
            try
            {
                if (Read(file, program) is { } manifest)
                    return manifest;
            }
            catch (InvalidDataException)
            {
                // The page of the extensions in that program says what is wrong.
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the name of a program as the user knows it.
    /// </summary>
    /// <param name="programId">The name of the program in the file.</param>
    /// <returns>The name.</returns>
    public static string GetProgramName(string programId)
        => s_programNames.GetValueOrDefault(programId, programId);

    /// <summary>
    /// Tells whether a text can be the id of an extension: parts that are each a valid name, with dots between them. So it can also name a file or a folder.
    /// </summary>
    /// <param name="id">The text.</param>
    /// <returns><see langword="true"/> when it can.</returns>
    public static bool IsValidId(string id)
        => id.Split('.').All(IsValidName);

    /// <summary>
    /// Tells whether a text can name an extension or one of its commands: letters and digits of ASCII, <c>-</c> and <c>_</c>.
    /// </summary>
    /// <param name="name">The text.</param>
    /// <returns><see langword="true"/> when it can.</returns>
    public static bool IsValidName(string name)
        => name.Length > 0 && name.All(static character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    // A text in another encoding than UTF-8 is an invalid operation, and it is found when the text is read.
    private static InvalidDataException CreateDamaged(Exception exception)
        => new($"{FileName} is damaged: {exception.Message}", exception);

    private static ExtensionManifest? Read(JsonElement root, string programId, IReadOnlyCollection<string> known)
    {
        if (root.ValueKind is not JsonValueKind.Object)
            throw new InvalidDataException($"{FileName} holds no description of an extension.");

        string id = Require(root, "id");

        if (!IsValidId(id))
            throw new InvalidDataException($"The id \"{id}\" in {FileName} may hold only letters, digits, \"-\", \"_\" and dots between them.");

        if (!root.TryGetProperty("programs", out JsonElement programs) || programs.ValueKind is not JsonValueKind.Object || !programs.EnumerateObject().Any())
            throw new InvalidDataException($"\"programs\" in {FileName} does not name the programs of the extension and their DLLs.");

        if (!programs.TryGetProperty(programId, out _))
        {
            // The program looks into the folder and finds nothing for it, which the author of the file may not have wanted.
            return programs.EnumerateObject().FirstOrDefault(program => !known.Contains(program.Name)) is { Value.ValueKind: not JsonValueKind.Undefined } unknown
                ? throw new InvalidDataException($"\"programs\" in {FileName} names \"{unknown.Name}\", which is none of {string.Join(", ", known)}.")
                : null;
        }

        string assembly = Require(programs, programId);

        CheckFileName(programId, assembly);

        string version = Require(root, "version");

        // Whatever compares two versions needs numbers, and a file that is out in the world keeps its version for good.
        if (!Version.TryParse(version, out _))
            throw new InvalidDataException($"The \"version\" in {FileName} is made of two to four numbers, such as 1.2, and it is \"{version}\".");

        var manifest = new ExtensionManifest(id, Require(root, "name"), version, Find(root, "author"), Find(root, "description"), assembly);

        return ReadLinks(root, manifest);
    }

    private static ExtensionManifest ReadLinks(JsonElement root, ExtensionManifest manifest)
    {
        if (Find(root, "shares") is { Length: > 0 } sharedFile)
        {
            CheckFileName("shares", sharedFile);

            manifest = manifest with { SharedFile = sharedFile };
        }

        return root.TryGetProperty("uses", out JsonElement uses) ? manifest with { Uses = ReadUses(uses) } : manifest;
    }

    private static IReadOnlyList<ExtensionUse> ReadUses(JsonElement uses)
    {
        if (uses.ValueKind is not JsonValueKind.Array || uses.EnumerateArray().Any(static use => use.ValueKind is not JsonValueKind.Object))
            throw new InvalidDataException($"\"uses\" in {FileName} is no list of extensions with an \"id\" and a \"version\".");

        ExtensionUse[] read = [.. uses.EnumerateArray().Select(ReadUse)];

        return read.DistinctBy(static use => use.Id, StringComparer.OrdinalIgnoreCase).Count() == read.Length
            ? read
            : throw new InvalidDataException($"\"uses\" in {FileName} names an extension twice.");
    }

    private static ExtensionUse ReadUse(JsonElement use)
    {
        string id = Require(use, "id");

        // A newer patch adds nothing that could be asked for, as with the libraries of the program.
        if (!Version.TryParse(Require(use, "version"), out Version? version) || version.Build >= 0)
            throw new InvalidDataException($"The \"version\" of \"{id}\" in {FileName} is made of two numbers, such as 1.2.");

        bool isOptional = use.TryGetProperty("optional", out JsonElement optional) && optional.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new InvalidDataException($"\"optional\" of \"{id}\" in {FileName} is true or false.")
        };

        return new(id, version, isOptional);
    }

    // A DLL lies in the folder of the extension, so a path is a mistake.
    private static void CheckFileName(string property, string file)
    {
        if (file.AsSpan().IndexOfAny('/', '\\', ':') >= 0)
            throw new InvalidDataException($"\"{property}\" in {FileName} is the name of a file and no path.");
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
