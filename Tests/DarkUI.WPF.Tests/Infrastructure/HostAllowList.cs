using System.IO;
using System.Text.Json;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The allow-lists of the host guard tests, kept in <c>Goldens/host-allowlists.json</c> and edited by hand: every entry carries the reason that the
/// form stays (a domain colour, a template that waits for its slice). An entry goes in the commit of the slice that removes the form. A colour literal
/// is allowed by its file and value (and the element that carries it), never by its line.
/// </summary>
internal static class HostAllowList
{
    /// <summary>A local template that is allowed: how many templates of the target the file may hold.</summary>
    public sealed record TemplateEntry(string File, string Target, int Count, string Reason);

    /// <summary>
    /// Colour literals that are allowed: the file, the value of the literal, the name of the element that carries it (<see langword="null"/> for any) and how
    /// many literals of that value the entry covers. The entry is anchored by what the literal says, not by its line, so a merge that moves the
    /// lines neither makes it stale nor lets another literal in.
    /// </summary>
    public sealed record LiteralEntry(string File, string Value, string? Element, int Count, string Reason);

    /// <summary>A C# file that may read colours: a domain palette or a colour with no token yet, and why.</summary>
    public sealed record CSharpColourEntry(string File, string Reason);

    private static readonly Lazy<JsonDocument> s_document = new(static () => JsonDocument.Parse(File.ReadAllText(FilePath)));

    /// <summary>The path of the file with the allow-lists.</summary>
    public static string FilePath => Path.Combine(RepoPaths.Goldens, "host-allowlists.json");

    /// <summary>The local templates that are allowed.</summary>
    public static IReadOnlyList<TemplateEntry> Templates()
        => [.. Entries("HostLocalTemplate").Select(static entry => new TemplateEntry(
            entry.GetProperty("file").GetString() ?? string.Empty,
            entry.GetProperty("target").GetString() ?? string.Empty,
            entry.GetProperty("count").GetInt32(),
            entry.GetProperty("reason").GetString() ?? string.Empty))];

    /// <summary>The colour literals that are allowed.</summary>
    public static IReadOnlyList<LiteralEntry> Literals()
        => [.. Entries("HostChromeLiteral").Select(static entry => new LiteralEntry(
            entry.GetProperty("file").GetString() ?? string.Empty,
            entry.GetProperty("value").GetString() ?? string.Empty,
            entry.TryGetProperty("element", out JsonElement element) ? element.GetString() : null,
            entry.GetProperty("count").GetInt32(),
            entry.GetProperty("reason").GetString() ?? string.Empty))];

    /// <summary>The host C# files that may read colours (<c>HostCSharpColourTests</c>).</summary>
    public static IReadOnlyList<CSharpColourEntry> CSharpColourFiles()
        => [.. Entries("HostCSharpColour").Select(static entry => new CSharpColourEntry(
            entry.GetProperty("file").GetString() ?? string.Empty,
            entry.GetProperty("reason").GetString() ?? string.Empty))];

    private static IEnumerable<JsonElement> Entries(string name)
        => s_document.Value.RootElement.GetProperty(name).EnumerateArray();
}
