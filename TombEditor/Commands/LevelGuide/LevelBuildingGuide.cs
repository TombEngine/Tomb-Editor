#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TombLib.AgentGuides;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelGuide;

/// <summary>
/// The level-building guide for agents: how to build spaces that Lara can use and how to light them, written in <c>docs/level-building-guide.md</c> and
/// built into the program, with the movement limits of a level filled in.
/// </summary>
/// <remarks>
/// <para>
/// The text names a movement limit in double braces, by the name that <c>rules.get</c> answers it under, such as <c>{{stepHeight}}</c>; <see cref="Render"/>
/// writes the value of the limit there, so the guide follows the movement setting of the level. A height reads as units and clicks (<c>384 units (1.5 clicks)</c>),
/// a gap as sectors. <c>{{name:clicksUp}}</c> and <c>{{name:clicksDown}}</c> give a height in whole clicks, rounded up (the room to build for a least height) or
/// down (the most to build for a highest one). The crawl height of a level without crawling reads as none.
/// </para>
/// </remarks>
public sealed class LevelBuildingGuide
{
    /// <summary>The name of the guide in the resources of the program.</summary>
    public const string ResourceName = "TombEditor.Commands.LevelGuide.level-building-guide.md";

    private const int Click = Level.FullClickHeight;

    private static readonly Regex s_placeholder = new(@"\{\{(?<name>[A-Za-z]+)(?::(?<format>[A-Za-z]+))?\}\}", RegexOptions.CultureInvariant);

    private static readonly Lazy<LevelBuildingGuide> s_embedded = new(static () => new LevelBuildingGuide(GuideText.OfResource(typeof(LevelBuildingGuide).Assembly, ResourceName)));

    private readonly GuideText _text;

    /// <summary>Makes a guide of a text.</summary>
    /// <param name="text">The text of the guide, in Markdown, with the placeholders of the limits.</param>
    public LevelBuildingGuide(string text)
        : this(new GuideText(text))
    { }

    private LevelBuildingGuide(GuideText text)
        => _text = text;

    /// <summary>Gets the guide that the program carries.</summary>
    public static LevelBuildingGuide Embedded
        => s_embedded.Value;

    /// <summary>Gets the sections of the guide, in their order.</summary>
    public IReadOnlyList<GuideSection> Sections
        => _text.Sections;

    /// <summary>Gets the text of the guide with the movement limits of a profile filled in.</summary>
    /// <param name="profile">The movement limits, as the level uses them (<see cref="MovementProfile.Of"/>).</param>
    /// <returns>The whole guide, in Markdown.</returns>
    /// <exception cref="FormatException">The text names a limit or a form of it that the guide does not know.</exception>
    public string Render(MovementProfile profile)
        => Fill(_text.Whole, profile);

    /// <summary>Gets the text of one section with the movement limits of a profile filled in.</summary>
    /// <param name="id">The id of the section (<see cref="GuideSection.Id"/>).</param>
    /// <param name="profile">The movement limits, as the level uses them.</param>
    /// <returns>The section with its heading, in Markdown, or <see langword="null"/> when the guide has no section of that id.</returns>
    /// <exception cref="FormatException">The text names a limit or a form of it that the guide does not know.</exception>
    public string? RenderSection(string id, MovementProfile profile)
        => _text.FindSection(id) is { } section ? Fill(section, profile) : null;

    /// <summary>Says that the guide lacks a section, and which ones it has.</summary>
    /// <param name="id">The id that was asked for.</param>
    /// <returns>The message.</returns>
    public string DescribeMissing(string id)
        => _text.DescribeMissing(id);

    private static string Fill(string text, MovementProfile profile)
        => s_placeholder.Replace(text, match => ValueOf(match.Groups["name"].Value, match.Groups["format"].Success ? match.Groups["format"].Value : null, profile));

    private static string ValueOf(string name, string? format, MovementProfile profile)
    {
        return name switch
        {
            "stepHeight" => Height(profile.StepHeight, format, name),
            "climbHeight" => Height(profile.ClimbHeight, format, name),
            "crawlHeight" => profile.CanCrawl ? Height(profile.CrawlHeight, format, name) : NoCrawl(format, name),
            "headroom" => Height(profile.Headroom, format, name),
            "swimHeight" => Height(profile.SwimHeight, format, name),
            "safeDropHeight" => Height(profile.SafeDropHeight, format, name),
            "waterExitHeight" => Height(profile.WaterExitHeight, format, name),
            "jumpLandingRise" => Height(profile.JumpLandingRise, format, name),
            "jumpGrabRise" => Height(profile.JumpGrabRise, format, name),
            "landingGap" => Gap(profile.LandingGap, format, name),
            "grabGap" => Gap(profile.GrabGap, format, name),
            _ => throw new FormatException($"The level-building guide names a limit that it does not know: {name}.")
        };
    }

    private static string Height(int units, string? format, string name)
    {
        return format switch
        {
            null => $"{units} units ({Clicks(units / (double)Click)})",
            "clicksUp" => Clicks(Math.Ceiling(units / (double)Click)),
            "clicksDown" => Clicks(Math.Floor(units / (double)Click)),
            _ => throw UnknownFormat(name, format)
        };
    }

    private static string NoCrawl(string? format, string name)
    {
        return format switch
        {
            null => "none (this level is judged without crawling)",
            "clicksUp" or "clicksDown" => "none",
            _ => throw UnknownFormat(name, format)
        };
    }

    private static string Gap(float sectors, string? format, string name)
    {
        if (format is not null)
            throw UnknownFormat(name, format);

        string count = sectors.ToString("0.##", CultureInfo.InvariantCulture);

        return count == "1" ? "1 sector" : count + " sectors";
    }

    private static string Clicks(double clicks)
    {
        string count = clicks.ToString("0.###", CultureInfo.InvariantCulture);

        return count == "1" ? "1 click" : count + " clicks";
    }

    private static FormatException UnknownFormat(string name, string format)
        => new($"The level-building guide asks for {name} in a form that it does not know: {format}.");
}
