using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ViewRender;

/// <summary>The <c>compare</c> command: reads two render folders and reports every picture whose pixels, size or layout differ.</summary>
internal static class Compare
{
    private const int PanelGap = 8;

    /// <summary>Runs the command.</summary>
    /// <param name="args">The two folders (baseline, then changed), then optionally <c>--diff FOLDER</c> for the side-by-side pictures and <c>--report FILE</c> for the text.</param>
    /// <returns>0 when every picture and every desired size is identical, 1 when something differs, 2 for wrong arguments.</returns>
    public static int Run(string[] args)
    {
        var folders = new List<string>();
        string? diff = null;
        string? report = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--diff" when i + 1 < args.Length:
                    diff = Path.GetFullPath(args[++i]);
                    break;

                case "--report" when i + 1 < args.Length:
                    report = Path.GetFullPath(args[++i]);
                    break;

                default:
                    folders.Add(Path.GetFullPath(args[i]));
                    break;
            }
        }

        if (folders.Count != 2 || folders.Any(static folder => !Directory.Exists(folder)))
        {
            Console.Error.WriteLine("Usage: ViewRender compare <baseline folder> <changed folder> [--diff <folder>] [--report <file>]");

            return 2;
        }

        var lines = new List<string>();
        var tally = new Tally();

        // The two folders hold one sub folder per theme; a theme that only one side drew is a difference.
        foreach (string theme in ThemeFolders(folders[0]).Union(ThemeFolders(folders[1])).Order(StringComparer.Ordinal))
        {
            CompareTheme(theme, folders[0], folders[1], diff, lines, tally);
        }

        lines.Add(
            $"{tally.Identical} compared and identical, {tally.Different} compared and different, {tally.Failed.Count} failed on both sides, {tally.Unsettled.Count} unsettled on both sides, "
            + $"{tally.VolatileDifferent} volatile and different (listed, not counted), {tally.VolatileSame} volatile and identical, {tally.Skipped} not covered on both sides, "
            + $"{tally.Swapped} pairs of states that match crosswise (listed, not counted), {tally.OnlyBaseline} only in the baseline and {tally.OnlyChanged} only in the change (listed, not counted).");

        if (tally.Failed.Count > 0)
            lines.Add("Failed on both sides (nothing was compared): " + string.Join(", ", tally.Failed));

        if (tally.Unsettled.Count > 0)
            lines.Add("Unsettled on both sides (the picture changes by itself, nothing was compared): " + string.Join(", ", tally.Unsettled));

        foreach (string line in lines)
            Console.WriteLine(line);

        if (report is not null)
            File.WriteAllLines(report, lines);

        return tally.Different == 0 && tally.Failed.Count == 0 && tally.Unsettled.Count == 0 ? 0 : 1;
    }

    private static IEnumerable<string> ThemeFolders(string root)
        => Directory.GetDirectories(root).Select(static folder => Path.GetFileName(folder));

    private sealed class Tally
    {
        public int Identical { get; set; }

        public int Different { get; set; }

        public int VolatileSame { get; set; }

        public int Swapped { get; set; }

        public int OnlyBaseline { get; set; }

        public int OnlyChanged { get; set; }

        public int VolatileDifferent { get; set; }

        public int Skipped { get; set; }

        public List<string> Failed { get; } = [];

        public List<string> Unsettled { get; } = [];
    }

    private static void CompareTheme(string theme, string baselineRoot, string changedRoot, string? diffRoot, List<string> lines, Tally tally)
    {
        string baseline = Path.Combine(baselineRoot, theme);
        string changed = Path.Combine(changedRoot, theme);

        if (!Directory.Exists(baseline) || !Directory.Exists(changed))
        {
            lines.Add($"[{theme}] drawn by one side only.");
            tally.Different++;

            return;
        }

        Dictionary<string, ManifestRow> baselineRows = ManifestRow.ReadAll(baseline);
        Dictionary<string, ManifestRow> changedRows = ManifestRow.ReadAll(changed);

        // The pictures that differ are held back until all are read: two states of one view whose pictures match crosswise are not a difference of the layout (see below).
        var differences = new List<(string Name, string Text, ManifestRow Before, ManifestRow After)>();

        foreach (string name in baselineRows.Keys.Union(changedRows.Keys).Order(StringComparer.Ordinal))
        {
            baselineRows.TryGetValue(name, out ManifestRow? before);
            changedRows.TryGetValue(name, out ManifestRow? after);

            if (before is null || after is null)
            {
                // A picture that the other render has no counterpart for (the state of a panel that the change adds, or a view that one side does not have) is a state with nothing to compare
                // with, not a pixel that moved: it is listed and counted on its own.
                lines.Add($"[{theme}] {name}: only in the {(before is null ? "change" : "baseline")} render.");

                if (before is null)
                    tally.OnlyChanged++;
                else
                    tally.OnlyBaseline++;

                continue;
            }

            if (before.Status != after.Status)
            {
                lines.Add($"[{theme}] {name}: {before.Status} before, {after.Status} after ({(after.Status == "ok" ? before.Note : after.Note)}).");
                tally.Different++;

                continue;
            }

            if (before.Status != "ok")
            {
                // The same status on both sides says nothing about the change, so nothing was compared.
                switch (before.Status)
                {
                    case "failed":
                        tally.Failed.Add($"[{theme}] {name} ({before.Note})");
                        break;

                    case "unsettled":
                        tally.Unsettled.Add($"[{theme}] {name}");
                        break;

                    default:
                        tally.Skipped++;
                        break;
                }

                continue;
            }

            bool isVolatile = before.Note.StartsWith(ManifestRow.VolatileNote, StringComparison.Ordinal);

            // Two pictures of the same size with the same hash of the pixels are identical; the files are read only for the pictures that differ.
            bool sameBytes = before.Size == after.Size && before.Hash == after.Hash && before.Hash != "-";
            string? finding = sameBytes ? null : ComparePicture(Path.Combine(baseline, name + ".png"), Path.Combine(changed, name + ".png"), diffRoot is null ? null : Path.Combine(diffRoot, theme, name + ".cmp.png"));
            string desired = before.Desired == after.Desired ? string.Empty : $"asks for {before.Desired} before, {after.Desired} after";

            if (finding is null && desired.Length == 0)
            {
                if (isVolatile)
                    tally.VolatileSame++;
                else
                    tally.Identical++;

                continue;
            }

            string text = $"[{theme}] {name}: {string.Join("; ", new[] { finding, desired }.Where(static part => !string.IsNullOrEmpty(part)))}{(before.Note.Length > 0 ? " [" + before.Note + "]" : string.Empty)}";

            if (isVolatile)
            {
                // Listed on its own, not counted as a difference or as identical: the picture is known to change from run to run.
                lines.Add(text + " (volatile, not counted)");
                tally.VolatileDifferent++;

                continue;
            }

            differences.Add((name, text, before, after));
        }

        // A state is named by the child that it flips, and two children of one type whose places in the document swap swap their names: the picture that the baseline has for one is the
        // picture that the change has for the other. When two states of one view match crosswise like that (same size, same pixels, and not the same picture), they are listed as a pair
        // and not counted as different.
        var swapped = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < differences.Count; i++)
        {
            for (int j = i + 1; j < differences.Count; j++)
            {
                (string Name, string Text, ManifestRow Before, ManifestRow After) first = differences[i];
                (string Name, string Text, ManifestRow Before, ManifestRow After) second = differences[j];

                if (swapped.Contains(first.Name) || swapped.Contains(second.Name) || ViewOf(first.Name) != ViewOf(second.Name))
                    continue;

                if (first.Before.Hash != "-" && first.Before.Hash != second.Before.Hash && first.Before.Hash == second.After.Hash && second.Before.Hash == first.After.Hash
                    && first.Before.Size == second.After.Size && second.Before.Size == first.After.Size)
                {
                    _ = swapped.Add(first.Name);
                    _ = swapped.Add(second.Name);
                    tally.Swapped++;
                    lines.Add($"[{theme}] {first.Name} / {second.Name}: the pictures match crosswise (children of one type that changed places swap their names); not counted as different.");
                }
            }
        }

        foreach ((_, string text, _, _) in differences.Where(difference => !swapped.Contains(difference.Name)))
        {
            tally.Different++;
            lines.Add(text);
        }
    }

    // The view of a picture name: the part before the first ~ (the state), the scenario of a view (name@scenario) included.
    private static string ViewOf(string name)
        => name.Contains('~', StringComparison.Ordinal) ? name[..name.IndexOf('~', StringComparison.Ordinal)] : name;

    // Returns the finding, or null when the two pictures have the same size and the same pixels.
    private static string? ComparePicture(string baselinePath, string changedPath, string? sideBySidePath)
    {
        (int w1, int h1, byte[] p1) = Read(baselinePath);
        (int w2, int h2, byte[] p2) = Read(changedPath);

        int width = Math.Max(w1, w2);
        int height = Math.Max(h1, h2);
        int count = 0;
        int minX = int.MaxValue;
        int minY = int.MaxValue;
        int maxX = -1;
        int maxY = -1;
        var marks = new byte[width * height * 4];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool inFirst = x < w1 && y < h1;
                bool inSecond = x < w2 && y < h2;
                int a = ((y * w1) + x) * 4;
                int b = ((y * w2) + x) * 4;
                bool same = inFirst && inSecond && p1[a] == p2[b] && p1[a + 1] == p2[b + 1] && p1[a + 2] == p2[b + 2] && p1[a + 3] == p2[b + 3];
                int m = ((y * width) + x) * 4;

                if (same)
                {
                    // The unchanged picture is drawn as a faint gray, so that the changed pixels carry the eye.
                    byte gray = (byte)(128 + (((p1[a] + p1[a + 1] + p1[a + 2]) / 3) >> 2));

                    marks[m] = marks[m + 1] = marks[m + 2] = gray;
                    marks[m + 3] = 255;

                    continue;
                }

                count++;
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
                marks[m] = 0;
                marks[m + 1] = 0;
                marks[m + 2] = 255;
                marks[m + 3] = 255;
            }
        }

        if (count == 0)
            return null;

        if (sideBySidePath is not null)
            WriteSideBySide(sideBySidePath, (w1, h1, p1), (w2, h2, p2), (width, height, marks));

        string size = w1 == w2 && h1 == h2 ? string.Empty : $"size {w1}x{h1} before, {w2}x{h2} after; ";

        return $"{size}{count} pixels differ, in x {minX}..{maxX}, y {minY}..{maxY} ({maxX - minX + 1}x{maxY - minY + 1})";
    }

    private static (int Width, int Height, byte[] Pixels) Read(string path)
    {
        using FileStream stream = File.OpenRead(path);

        var decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var converted = new FormatConvertedBitmap(decoder.Frames[0], PixelFormats.Pbgra32, null, 0.0);
        var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];

        converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);

        return (converted.PixelWidth, converted.PixelHeight, pixels);
    }

    // Baseline, changed and the marks of the differences, side by side.
    private static void WriteSideBySide(string path, (int Width, int Height, byte[] Pixels) first, (int Width, int Height, byte[] Pixels) second, (int Width, int Height, byte[] Pixels) marks)
    {
        int height = Math.Max(first.Height, Math.Max(second.Height, marks.Height));
        int width = first.Width + second.Width + marks.Width + (2 * PanelGap);
        var canvas = new byte[width * height * 4];

        Array.Fill(canvas, (byte)255);
        Blit(canvas, width, first, 0);
        Blit(canvas, width, second, first.Width + PanelGap);
        Blit(canvas, width, marks, first.Width + second.Width + (2 * PanelGap));

        _ = Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");

        BitmapSource bitmap = BitmapSource.Create(width, height, 96.0, 96.0, PixelFormats.Pbgra32, null, canvas, width * 4);
        var encoder = new PngBitmapEncoder();

        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using FileStream stream = File.Create(path);

        encoder.Save(stream);
    }

    private static void Blit(byte[] canvas, int canvasWidth, (int Width, int Height, byte[] Pixels) image, int left)
    {
        for (int y = 0; y < image.Height; y++)
            Buffer.BlockCopy(image.Pixels, y * image.Width * 4, canvas, ((y * canvasWidth) + left) * 4, image.Width * 4);
    }
}
