#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace TombLib.AgentGuides;

/// <summary>The text of a guide for agents, in Markdown, which reads whole or one section at a time.</summary>
/// <remarks>
/// The sections are the second-level headings of the text (<c>## </c>), named by their title in lower case with dashes.
/// </remarks>
public sealed class GuideText
{
    private const string SectionPrefix = "## ";

    private readonly IReadOnlyList<(GuideSection Section, int Start)> _spans;

    /// <summary>Makes a guide of a text.</summary>
    /// <param name="text">The text of the guide, in Markdown.</param>
    public GuideText(string text)
    {
        Whole = text.ReplaceLineEndings("\n");
        _spans = [.. FindSections(Whole)];
        Sections = [.. _spans.Select(static span => span.Section)];
    }

    /// <summary>Gets the whole text, with LF line ends.</summary>
    public string Whole { get; }

    /// <summary>Gets the sections, in their order.</summary>
    public IReadOnlyList<GuideSection> Sections { get; }

    /// <summary>Reads a guide that a program carries as a resource.</summary>
    /// <param name="assembly">The assembly that holds the resource.</param>
    /// <param name="resourceName">The name of the resource.</param>
    /// <returns>The guide.</returns>
    /// <exception cref="InvalidOperationException">The assembly has no resource of the name.</exception>
    public static GuideText OfResource(Assembly assembly, string resourceName)
    {
        using Stream stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"The program carries no resource {resourceName}.");
        using var reader = new StreamReader(stream, Encoding.UTF8);

        return new GuideText(reader.ReadToEnd());
    }

    /// <summary>Gets one section.</summary>
    /// <param name="id">The id of the section (<see cref="GuideSection.Id"/>).</param>
    /// <returns>The section with its heading, or <see langword="null"/> when the guide has no section of that id.</returns>
    public string? FindSection(string id)
    {
        for (int index = 0; index < _spans.Count; index++)
        {
            if (!string.Equals(_spans[index].Section.Id, id, StringComparison.Ordinal))
                continue;

            int start = _spans[index].Start;
            int end = index + 1 < _spans.Count ? _spans[index + 1].Start : Whole.Length;

            return Whole[start..end].TrimEnd() + "\n";
        }

        return null;
    }

    /// <summary>Says that the guide lacks a section, and which ones it has.</summary>
    /// <param name="id">The id that was asked for.</param>
    /// <returns>The message.</returns>
    public string DescribeMissing(string id)
        => $"The guide has no section {id}. Its sections are {string.Join(", ", Sections.Select(static section => section.Id))}.";

    private static IEnumerable<(GuideSection Section, int Start)> FindSections(string text)
    {
        int start = 0;

        while (start < text.Length)
        {
            int end = text.IndexOf('\n', start);
            int next = end < 0 ? text.Length : end + 1;
            string line = text[start..(end < 0 ? text.Length : end)];

            if (line.StartsWith(SectionPrefix, StringComparison.Ordinal))
            {
                string title = line[SectionPrefix.Length..].Trim();

                yield return (new GuideSection(IdOf(title), title), start);
            }

            start = next;
        }
    }

    // "Ladders: climbable walls" becomes "ladders-climbable-walls".
    private static string IdOf(string title)
    {
        var id = new StringBuilder();

        foreach (char character in title.ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(character))
                id.Append(character);
            else if (id.Length > 0 && id[^1] != '-')
                id.Append('-');
        }

        return id.ToString().TrimEnd('-');
    }
}
