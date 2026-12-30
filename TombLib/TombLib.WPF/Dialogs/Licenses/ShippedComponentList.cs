#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using TombLib.Updates;

namespace TombLib.WPF.Dialogs.Licenses;

/// <summary>
/// The components of other authors that the suite ships, with their licenses: <c>components.json</c> in the folder <c>Licenses</c> beside the programs, with the full texts next to it.
/// The list is the only source: the About window shows it, and <c>ExternalResources.md</c> is written from it.
/// </summary>
public sealed class ShippedComponentList
{
    /// <summary>The name of the folder beside the programs.</summary>
    public const string FolderName = "Licenses";

    /// <summary>The name of the file with the list.</summary>
    public const string FileName = "components.json";

    private static readonly JsonSerializerOptions s_options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    private readonly string _folder;

    private ShippedComponentList(string folder, IReadOnlyList<ShippedComponent> components)
    {
        _folder = folder;
        Components = components;
    }

    /// <summary>Gets the folder of the running program.</summary>
    public static string ProgramFolder => Path.Combine(DefaultPaths.ProgramDirectory, FolderName);

    /// <summary>Gets every component of the suite, in the order of the file.</summary>
    public IReadOnlyList<ShippedComponent> Components { get; }

    /// <summary>Reads the list of a folder.</summary>
    /// <param name="folder">The folder, such as <see cref="ProgramFolder"/>.</param>
    /// <returns>The list.</returns>
    /// <exception cref="IOException">The file is missing or cannot be read.</exception>
    /// <exception cref="JsonException">The file does not hold a list.</exception>
    public static ShippedComponentList Load(string folder)
    {
        using FileStream stream = File.OpenRead(Path.Combine(folder, FileName));
        FileContent content = JsonSerializer.Deserialize<FileContent>(stream, s_options) ?? throw new JsonException("The file holds no list.");

        // The reader checks the members, but not the entries of a list.
        if (content.Components.Any(static component => component is null || HasNull(component.Packages, component.Copyright, component.Texts, component.UsedBy)))
            throw new JsonException("The list has an entry without a value.");

        return new ShippedComponentList(folder, content.Components);
    }

    /// <summary>Gets what one program uses, sorted by name.</summary>
    /// <param name="app">The program.</param>
    /// <returns>The components.</returns>
    public IReadOnlyList<ShippedComponent> GetComponentsOf(SuiteApp app)
        => [.. Components.Where(component => component.IsUsedBy(app)).OrderBy(static component => component.Name, StringComparer.OrdinalIgnoreCase)];

    /// <summary>Reads the full text of the license of a component, with the notices that come with it.</summary>
    /// <param name="component">The component.</param>
    /// <returns>The text, empty for a component without one.</returns>
    /// <exception cref="IOException">A file is missing or cannot be read.</exception>
    public string ReadText(ShippedComponent component)
        => string.Join(Environment.NewLine + Environment.NewLine, component.Texts.Select(file => File.ReadAllText(Path.Combine(_folder, file))));

    private static bool HasNull(params IReadOnlyList<string>[] lists)
        => lists.Any(static list => list.Any(static text => text is null));

    private sealed record FileContent
    {
        public required IReadOnlyList<ShippedComponent> Components { get; init; }
    }
}
