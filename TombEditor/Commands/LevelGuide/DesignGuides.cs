#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using TombLib.AgentGuides;
using TombLib.LevelData.Analysis.Statistics;

namespace TombEditor.Commands.LevelGuide;

/// <summary>
/// The guides for agents on how the levels of a game are designed, written in <c>docs/design-guides</c> and built into the program: one file for each style, named after it. They hold loose suggestions, which an agent
/// reads only when the user wants a level of that style.
/// </summary>
/// <remarks>
/// A new file in the folder is a new guide; its heading is the title, and its first paragraph says when to use it. A file with the numbers of its sample levels (<see cref="StyleNumbers"/>) can lie
/// beside it, with the same name and the extension json. A longer text with more numbers can lie in the folder <c>references</c>, with the same name; it is read only when it is asked for, so the guide stays
/// short.
/// </remarks>
public static class DesignGuides
{
    private const string ResourcePrefix = "TombEditor.Commands.LevelGuide.Design.";
    private const string Extension = ".md";
    private const string ReferencePrefix = "TombEditor.Commands.LevelGuide.DesignReference.";
    private const string NumbersPrefix = "TombEditor.Commands.LevelGuide.DesignNumbers.";
    private const string NumbersExtension = ".json";

    private static readonly Lazy<IReadOnlyDictionary<string, GuideText>> s_guides = new(static () => Load(ResourcePrefix));
    private static readonly Lazy<IReadOnlyDictionary<string, GuideText>> s_references = new(static () => Load(ReferencePrefix));

    /// <summary>Gets what there is to read, in the order of the ids.</summary>
    public static IReadOnlyList<DesignGuideInfo> List { get; } = [.. s_guides.Value.OrderBy(static guide => guide.Key, StringComparer.Ordinal).Select(static guide => Describe(guide.Key, guide.Value))];

    /// <summary>Finds a guide.</summary>
    /// <param name="id">The id of the guide (<see cref="DesignGuideInfo.Id"/>).</param>
    /// <returns>The guide, or <see langword="null"/> when there is none of that id.</returns>
    public static GuideText? Find(string id)
        => s_guides.Value.GetValueOrDefault(id);

    /// <summary>Finds the reference of a guide: the numbers behind it, which only a level planned in detail needs.</summary>
    /// <param name="id">The id of the guide.</param>
    /// <returns>The reference, or <see langword="null"/> when the guide has none.</returns>
    public static GuideText? FindReference(string id)
        => s_references.Value.GetValueOrDefault(id);

    /// <summary>Tells that there is no guide of an id, and which there are.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The sentences.</returns>
    public static string DescribeMissing(string id)
        => $"There is no design guide {id}. There are {string.Join(", ", List.Select(static info => info.Id))}.";

    /// <summary>Finds the numbers of the sample levels that a guide is about.</summary>
    /// <param name="id">The id of the guide.</param>
    /// <returns>The numbers, or <see langword="null"/> when the guide has none.</returns>
    public static StyleNumbers? FindNumbers(string id)
    {
        using Stream? stream = typeof(DesignGuides).Assembly.GetManifestResourceStream(NumbersPrefix + id + NumbersExtension);

        return stream is null ? null : StyleNumbers.FromStream(stream);
    }

    private static Dictionary<string, GuideText> Load(string prefix)
    {
        Assembly assembly = typeof(DesignGuides).Assembly;

        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .ToDictionary(name => name[prefix.Length..^Extension.Length], name => GuideText.OfResource(assembly, name), StringComparer.Ordinal);
    }

    // The heading, an empty line and the paragraph that says when the guide is meant.
    private static DesignGuideInfo Describe(string id, GuideText guide)
    {
        string[] parts = guide.Whole.Split("\n\n", 3);

        return new DesignGuideInfo(id, parts[0].TrimStart('#', ' '), parts[1].Replace('\n', ' '), FindReference(id) is not null);
    }
}

/// <summary>One of the guides on the design of levels.</summary>
/// <param name="Id">The id of the guide.</param>
/// <param name="Title">The title.</param>
/// <param name="Use">When to use it.</param>
/// <param name="HasReference">Whether there is a reference with more numbers.</param>
public sealed record DesignGuideInfo(
    [property: Description("The id of the guide, to pass as guide to read it.")] string Id,
    [property: Description("The title of the guide.")] string Title,
    [property: Description("When to use the guide.")] string Use,
    [property: Description("Whether the guide has a reference with the numbers behind it, which reference: true reads.")] bool HasReference);
