using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ViewRender;

/// <summary>One line of a manifest: what the tool did with one picture of one view.</summary>
/// <param name="Name">The name of the picture (the type name, and <c>~c1.2</c> for a collapsed state).</param>
/// <param name="Host">The host that ran the view.</param>
/// <param name="Status"><c>ok</c>; <c>failed</c> (the view threw); <c>unsettled</c> (it never stopped changing); or <c>skipped</c> (the tool cannot create it, which the README lists).</param>
/// <param name="Size">The size of the picture, <c>WxH</c>, or <c>-</c>.</param>
/// <param name="Desired">The size that the view asks for when nothing limits it, or <c>-</c>.</param>
/// <param name="DataContext">The data context that the tool made, or <c>-</c>.</param>
/// <param name="Hash">The first 16 bytes of the SHA-256 of the pixels, or <c>-</c>.</param>
/// <param name="Note">The reason for a failure or a skip, or what a collapsed state collapsed.</param>
internal sealed record ManifestRow(string Name, HostKind Host, string Status, string Size, string Desired, string DataContext, string Hash, string Note)
{
    /// <summary>The start of the note of a picture that is known to change between two renders of the same build; a difference in it is listed but does not count.</summary>
    public const string VolatileNote = "volatile:";

    private const string Header = "name\thost\tstatus\tsize\tdesired\tdatacontext\thash\tnote";

    /// <summary>Makes the row of a picture that was drawn.</summary>
    /// <param name="name">The name of the picture.</param>
    /// <param name="host">The host.</param>
    /// <param name="picture">The picture.</param>
    /// <param name="dataContext">The data context that the tool made.</param>
    /// <param name="note">What a collapsed state collapsed, or an empty text.</param>
    /// <returns>The row.</returns>
    public static ManifestRow Drawn(string name, HostKind host, Picture picture, string dataContext, string note)
    {
        string text = note;

        if (picture.Frozen > 0)
            text = (text + " froze " + picture.Frozen + " animations.").Trim();

        if (!picture.Settled)
            text = (text + " unsettled: the picture still changed in every re-take.").Trim();

        return new ManifestRow(
            name,
            host,
            picture.Settled ? "ok" : "unsettled",
            Format(picture.Width, picture.Height),
            Format(picture.Desired.Width, picture.Desired.Height),
            dataContext,
            Convert.ToHexString(SHA256.HashData(picture.Pixels), 0, 16),
            text);
    }

    /// <summary>Saves the picture of a view and makes its row; a view that threw on the dispatcher while it was drawn is a failure, and its picture is not kept.</summary>
    /// <param name="folder">The theme folder.</param>
    /// <param name="name">The name of the picture.</param>
    /// <param name="host">The host.</param>
    /// <param name="picture">The picture.</param>
    /// <param name="dataContext">The data context that the tool made.</param>
    /// <param name="note">What a collapsed state collapsed, or an empty text.</param>
    /// <returns>The row.</returns>
    public static ManifestRow Save(string folder, string name, HostKind host, Picture picture, string dataContext, string note)
    {
        string[] unhandled = RenderHost.TakeUnhandled();

        if (unhandled.Length > 0)
            return Missing(name, host, "failed", "threw on the dispatcher: " + string.Join(" | ", unhandled.Distinct().Take(3)));

        File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.Png);

        return Drawn(name, host, picture, dataContext, note);
    }

    /// <summary>Makes the row of a view that could not be drawn.</summary>
    /// <param name="name">The name of the picture.</param>
    /// <param name="host">The host.</param>
    /// <param name="status"><c>failed</c> or <c>skipped</c>.</param>
    /// <param name="reason">Why.</param>
    /// <returns>The row.</returns>
    public static ManifestRow Missing(string name, HostKind host, string status, string reason)
        => new(name, host, status, "-", "-", "-", "-", reason);

    /// <summary>Writes the rows of a host to a file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="rows">The rows.</param>
    public static void Write(string path, IEnumerable<ManifestRow> rows)
    {
        var text = new StringBuilder(Header).Append('\n');

        foreach (ManifestRow row in rows.OrderBy(static row => row.Name, StringComparer.Ordinal))
        {
            text.Append(string.Join('\t', row.Name, row.Host, row.Status, row.Size, row.Desired, row.DataContext, row.Hash, Clean(row.Note))).Append('\n');
        }

        File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
    }

    /// <summary>Reads every manifest of a theme folder.</summary>
    /// <param name="folder">The theme folder.</param>
    /// <returns>The rows by name.</returns>
    public static Dictionary<string, ManifestRow> ReadAll(string folder)
    {
        var rows = new Dictionary<string, ManifestRow>(StringComparer.Ordinal);

        foreach (string file in Directory.GetFiles(folder, "manifest-*.tsv").OrderBy(static file => file, StringComparer.Ordinal))
        {
            foreach (string line in File.ReadLines(file).Skip(1))
            {
                string[] cells = line.Split('\t');

                if (cells.Length < 8)
                    continue;

                rows[cells[0]] = new ManifestRow(cells[0], Enum.Parse<HostKind>(cells[1]), cells[2], cells[3], cells[4], cells[5], cells[6], cells[7]);
            }
        }

        return rows;
    }

    private static string Format(double width, double height)
        => string.Create(CultureInfo.InvariantCulture, $"{width:0.##}x{height:0.##}");

    private static string Clean(string text)
        => text.ReplaceLineEndings(" ").Replace('\t', ' ');
}
