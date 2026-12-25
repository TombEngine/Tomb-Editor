#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using TombLib.AgentGuides;

namespace TombEditor.Commands.LevelGuide;

/// <summary>
/// The guides for agents on how the levels of a game are designed, written in <c>docs/design-guides</c> and built into the program: one file for each style, named after it. They hold loose suggestions, which an agent
/// reads only when the user wants a level of that style.
/// </summary>
/// <remarks>A new file in the folder is a new guide; its heading is the title, and its first paragraph says when to use it.</remarks>
public static class DesignGuides
{
    private const string ResourcePrefix = "TombEditor.Commands.LevelGuide.Design.";
    private const string Extension = ".md";

    private static readonly Lazy<IReadOnlyDictionary<string, GuideText>> s_guides = new(Load);

    /// <summary>Gets what there is to read, in the order of the ids.</summary>
    public static IReadOnlyList<DesignGuideInfo> List { get; } = [.. s_guides.Value.OrderBy(static guide => guide.Key, StringComparer.Ordinal).Select(static guide => Describe(guide.Key, guide.Value))];

    /// <summary>Finds a guide.</summary>
    /// <param name="id">The id of the guide (<see cref="DesignGuideInfo.Id"/>).</param>
    /// <returns>The guide, or <see langword="null"/> when there is none of that id.</returns>
    public static GuideText? Find(string id)
        => s_guides.Value.GetValueOrDefault(id);

    private static Dictionary<string, GuideText> Load()
    {
        Assembly assembly = typeof(DesignGuides).Assembly;

        return assembly.GetManifestResourceNames()
            .Where(static name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .ToDictionary(static name => name[ResourcePrefix.Length..^Extension.Length], name => GuideText.OfResource(assembly, name), StringComparer.Ordinal);
    }

    // The heading, an empty line and the paragraph that says when the guide is meant.
    private static DesignGuideInfo Describe(string id, GuideText guide)
    {
        string[] parts = guide.Whole.Split("\n\n", 3);

        return new DesignGuideInfo(id, parts[0].TrimStart('#', ' '), parts[1].Replace('\n', ' '));
    }
}

/// <summary>One of the guides on the design of levels.</summary>
/// <param name="Id">The id of the guide.</param>
/// <param name="Title">The title.</param>
/// <param name="Use">When to use it.</param>
public sealed record DesignGuideInfo(
    [property: Description("The id of the guide, to pass as guide to read it.")] string Id,
    [property: Description("The title of the guide.")] string Title,
    [property: Description("When to use the guide.")] string Use);
