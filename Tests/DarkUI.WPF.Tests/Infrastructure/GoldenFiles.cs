using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// Compares what a test measured with the committed golden file. A golden is only ever rewritten on purpose: set the environment
/// variable <c>DARKUI_REGENERATE=1</c> for the run. A failing comparison never rewrites anything; it writes what it measured under
/// <c>artifacts/</c> and says how to regenerate.
/// </summary>
internal static class GoldenFiles
{
    public const string RegenerateVariable = "DARKUI_REGENERATE";

    /// <summary>Gets a value that says whether this run rewrites the goldens instead of comparing with them.</summary>
    public static bool Regenerating
        => string.Equals(Environment.GetEnvironmentVariable(RegenerateVariable), "1", StringComparison.Ordinal);

    /// <summary>How a person regenerates the goldens of one test class, for the failure messages.</summary>
    public static string HowToRegenerate(string testClass)
        => $"If the change is intended, regenerate the golden on purpose: set the environment variable {RegenerateVariable}=1 and run "
            + $"'dotnet test Tests/DarkUI.WPF.Tests -p:Platform=x64 --filter ClassName~{testClass}', then review and commit the diff of Tests/DarkUI.WPF.Tests/Goldens. "
            + "Size goldens, and the Dark goldens outside phases 3c and 3d, may only change with the approval of the owner (plan, section 1).";

    /// <summary>Compares a text golden, or rewrites it when regenerating.</summary>
    /// <param name="relativePath">The path of the golden below the <c>Goldens</c> folder.</param>
    /// <param name="actual">The text that the test measured.</param>
    /// <param name="testClass">The test class, for the regeneration command of the failure message.</param>
    public static void AssertText(string relativePath, string actual, string testClass)
    {
        string path = Path.Combine(RepoPaths.Goldens, relativePath);
        string normalized = Normalize(actual);

        if (Regenerating)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, normalized.Replace("\n", "\r\n"), new UTF8Encoding(false));

            return;
        }

        if (!File.Exists(path))
        {
            WriteActual(relativePath, normalized);
            Assert.Fail($"The golden file {RepoPaths.Relative(path)} does not exist. {HowToRegenerate(testClass)}");
        }

        string expected = Normalize(File.ReadAllText(path));

        if (string.Equals(expected, normalized, StringComparison.Ordinal))
            return;

        string actualPath = WriteActual(relativePath, normalized);

        Assert.Fail(
            $"{RepoPaths.Relative(path)} differs from what was measured (the measured file is {RepoPaths.Relative(actualPath)}):"
            + Environment.NewLine + DescribeDifference(expected, normalized)
            + Environment.NewLine + HowToRegenerate(testClass));
    }

    /// <summary>Compares a PNG golden pixel by pixel at tolerance 0, or rewrites it when regenerating.</summary>
    public static void AssertImage(string relativePath, BitmapSource actual, string testClass, Func<int, int, string> describeCell)
    {
        string path = Path.Combine(RepoPaths.Goldens, relativePath);

        if (Regenerating)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            SavePng(actual, path);

            return;
        }

        string actualPath = Path.Combine(RepoPaths.Artifacts, "golden-actual", relativePath);

        if (!File.Exists(path))
        {
            SavePng(actual, actualPath);
            Assert.Fail($"The golden image {RepoPaths.Relative(path)} does not exist. {HowToRegenerate(testClass)}");
        }

        BitmapSource expected = LoadPng(path);

        if (expected.PixelWidth != actual.PixelWidth || expected.PixelHeight != actual.PixelHeight)
        {
            SavePng(actual, actualPath);
            Assert.Fail(
                $"{RepoPaths.Relative(path)} is {expected.PixelWidth}x{expected.PixelHeight} but {actual.PixelWidth}x{actual.PixelHeight} was drawn "
                + $"(the drawn image is {RepoPaths.Relative(actualPath)}). {HowToRegenerate(testClass)}");
        }

        byte[] expectedPixels = ReadPixels(expected);
        byte[] actualPixels = ReadPixels(actual);

        if (expectedPixels.AsSpan().SequenceEqual(actualPixels))
            return;

        var cells = new SortedSet<string>(StringComparer.Ordinal);
        int stride = actual.PixelWidth * 4;
        var difference = new byte[expectedPixels.Length];

        for (int y = 0; y < actual.PixelHeight; y++)
        {
            for (int x = 0; x < actual.PixelWidth; x++)
            {
                int index = (y * stride) + (x * 4);
                bool differs = expectedPixels[index] != actualPixels[index]
                    || expectedPixels[index + 1] != actualPixels[index + 1]
                    || expectedPixels[index + 2] != actualPixels[index + 2]
                    || expectedPixels[index + 3] != actualPixels[index + 3];

                if (differs)
                {
                    cells.Add(describeCell(x, y));

                    // Differences are drawn in red over a dimmed copy of the drawn image.
                    difference[index] = 0;
                    difference[index + 1] = 0;
                    difference[index + 2] = 255;
                    difference[index + 3] = 255;
                }
                else
                {
                    difference[index] = (byte)(actualPixels[index] / 4);
                    difference[index + 1] = (byte)(actualPixels[index + 1] / 4);
                    difference[index + 2] = (byte)(actualPixels[index + 2] / 4);
                    difference[index + 3] = 255;
                }
            }
        }

        SavePng(actual, actualPath);

        string differencePath = Path.ChangeExtension(actualPath, ".diff.png");

        SavePng(BitmapSource.Create(actual.PixelWidth, actual.PixelHeight, 96, 96, PixelFormats.Bgra32, null, difference, stride), differencePath);

        Assert.Fail(
            $"{RepoPaths.Relative(path)} differs in {cells.Count} cell(s): {string.Join(", ", cells.Take(40))}{(cells.Count > 40 ? ", ..." : string.Empty)}. "
            + $"The drawn image is {RepoPaths.Relative(actualPath)} and the difference is {RepoPaths.Relative(differencePath)}. {HowToRegenerate(testClass)}");
    }

    public static byte[] ReadPixels(BitmapSource bitmap)
    {
        var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];

        converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);

        return pixels;
    }

    public static void SavePng(BitmapSource bitmap, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var encoder = new PngBitmapEncoder();

        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using FileStream stream = File.Create(path);

        encoder.Save(stream);
    }

    public static BitmapSource LoadPng(string path)
    {
        using FileStream stream = File.OpenRead(path);

        var decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

        return decoder.Frames[0];
    }

    private static string Normalize(string text)
        => text.Replace("\r\n", "\n").TrimEnd('\n') + "\n";

    private static string WriteActual(string relativePath, string text)
    {
        string path = Path.Combine(RepoPaths.Artifacts, "golden-actual", relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text.Replace("\n", "\r\n"), new UTF8Encoding(false));

        return path;
    }

    private static string DescribeDifference(string expected, string actual)
    {
        string[] expectedLines = expected.Split('\n');
        string[] actualLines = actual.Split('\n');
        HashSet<string> expectedSet = [.. expectedLines.Select(static line => line.TrimEnd(','))];
        HashSet<string> actualSet = [.. actualLines.Select(static line => line.TrimEnd(','))];
        var lines = new List<string>();

        foreach (string line in actualLines.Where(line => !expectedSet.Contains(line.TrimEnd(','))))
            lines.Add("  measured now : " + line);

        foreach (string line in expectedLines.Where(line => !actualSet.Contains(line.TrimEnd(','))))
            lines.Add("  in the golden: " + line);

        const int limit = 30;

        return string.Join(Environment.NewLine, lines.Take(limit)) + (lines.Count > limit ? Environment.NewLine + $"  ... and {lines.Count - limit} more lines" : string.Empty);
    }
}
