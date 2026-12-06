using System.IO;
using System.Text.Json;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The allow-lists of the host guard tests, kept in <c>Goldens/host-allowlists.json</c> and edited by hand: every entry carries the reason that the
/// form stays (a domain colour, a template that waits for its slice). An entry goes in the commit of the slice that removes the form.
/// </summary>
internal static class HostAllowList
{
    /// <summary>A local template that is allowed: how many templates of the target the file may hold.</summary>
    public sealed record TemplateEntry(string File, string Target, int Count, string Reason);

    /// <summary>A range of lines of a file in which colour literals are allowed.</summary>
    public sealed record LiteralEntry(string File, int FromLine, int ToLine, string Reason);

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

    /// <summary>The ranges of lines in which colour literals are allowed.</summary>
    public static IReadOnlyList<LiteralEntry> Literals()
        => [.. Entries("HostChromeLiteral").Select(static entry => new LiteralEntry(
            entry.GetProperty("file").GetString() ?? string.Empty,
            entry.GetProperty("fromLine").GetInt32(),
            entry.GetProperty("toLine").GetInt32(),
            entry.GetProperty("reason").GetString() ?? string.Empty))];

    private static IEnumerable<JsonElement> Entries(string name)
        => s_document.Value.RootElement.GetProperty(name).EnumerateArray();
}
