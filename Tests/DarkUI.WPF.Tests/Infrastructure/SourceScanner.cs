using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// A XAML or C# source file of the repository, with its comments blanked out and the line breaks kept, so that a scan reports the
/// line that a person finds in the editor.
/// </summary>
internal sealed record SourceFile(string RelativePath, string Code)
{
    public bool IsXaml => RelativePath.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets the 1-based line of an offset in <see cref="Code"/>.</summary>
    public int LineOf(int offset)
    {
        int line = 1;

        for (int i = 0; i < offset && i < Code.Length; i++)
        {
            if (Code[i] == '\n')
                line++;
        }

        return line;
    }
}

/// <summary>
/// Reads the XAML and C# sources of the product for the scan tests: the guard tests of resource keys, overlay brushes and animations.
/// The tests, the tools of the repository (the Tools folder at the root: the codemod names the old keys, ViewRender reads the background to draw on) and the build output are not scanned: they name the bad cases on purpose.
/// </summary>
internal static class SourceScanner
{
    private static readonly string[] s_excludedFolders =
    [
        "bin", "obj", ".git", ".vs", ".vscode", ".claude", "node_modules", "artifacts", "TestResults", "packages", "Tests",
        "Build (x64)", "BuildRelease (x64)", "Build (x86)", "BuildRelease (x86)", "Modernization Archive", "Libs"
    ];

    private static readonly Lazy<IReadOnlyList<SourceFile>> s_files = new(ReadAll);

    /// <summary>Every XAML and C# file of the product, without comments.</summary>
    public static IReadOnlyList<SourceFile> Files => s_files.Value;

    /// <summary>The files below one folder of the repository, such as <c>DarkUI/DarkUI.WPF</c>.</summary>
    public static IEnumerable<SourceFile> FilesBelow(params string[] folders)
        => Files.Where(file => folders.Any(folder => file.RelativePath.StartsWith(folder.TrimEnd('/') + "/", StringComparison.Ordinal)));

    /// <summary>The paths of the XAML files of the product, as they are on disk (comments included), in the order of the path.</summary>
    public static IEnumerable<string> XamlPaths()
        => Walk(RepoPaths.Root).Where(static path => path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal);

    private static IReadOnlyList<SourceFile> ReadAll()
    {
        var files = new List<SourceFile>();

        foreach (string path in Walk(RepoPaths.Root))
        {
            string text = File.ReadAllText(path);
            string code = path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) ? StripXamlComments(text) : StripCSharpComments(text);

            files.Add(new SourceFile(RepoPaths.Relative(path), code));
        }

        files.Sort(static (a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));

        return files;
    }

    private static IEnumerable<string> Walk(string folder)
    {
        foreach (string file in Directory.EnumerateFiles(folder))
        {
            if (file.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                yield return file;
        }

        foreach (string sub in Directory.EnumerateDirectories(folder))
        {
            string name = Path.GetFileName(sub);

            bool isRootTools = string.Equals(name, "Tools", StringComparison.OrdinalIgnoreCase) && string.Equals(folder, RepoPaths.Root, StringComparison.OrdinalIgnoreCase);

            if (isRootTools || s_excludedFolders.Contains(name, StringComparer.OrdinalIgnoreCase) || name.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (string file in Walk(sub))
                yield return file;
        }
    }

    /// <summary>Blanks the comments of a XAML file and keeps the line breaks.</summary>
    public static string StripXamlComments(string text)
        => Regex.Replace(text, "<!--.*?-->", static match => Blank(match.Value), RegexOptions.Singleline);

    /// <summary>
    /// Blanks the comments of a C# file and keeps the line breaks. Strings and characters are left alone, so a <c>//</c> inside a string is
    /// not taken for a comment.
    /// </summary>
    public static string StripCSharpComments(string text)
    {
        var result = new StringBuilder(text.Length);
        int i = 0;

        while (i < text.Length)
        {
            char c = text[i];

            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n')
                {
                    result.Append(' ');
                    i++;
                }
            }
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
            {
                int end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);

                end = end < 0 ? text.Length : end + 2;
                result.Append(Blank(text[i..end]));
                i = end;
            }
            else if (c == '"')
            {
                i = CopyString(text, i, result);
            }
            else if (c == '\'')
            {
                i = CopyCharacter(text, i, result);
            }
            else
            {
                result.Append(c);
                i++;
            }
        }

        return result.ToString();
    }

    private static int CopyString(string text, int start, StringBuilder result)
    {
        bool verbatim = start > 0 && (text[start - 1] == '@' || (start > 1 && text[start - 1] == '$' && text[start - 2] == '@') || (start > 1 && text[start - 1] == '@' && text[start - 2] == '$'));

        // A raw string literal opens with three quotes and closes with three.
        if (string.CompareOrdinal(text, start, "\"\"\"", 0, 3) == 0)
        {
            int close = text.IndexOf("\"\"\"", start + 3, StringComparison.Ordinal);

            close = close < 0 ? text.Length : close + 3;
            result.Append(text, start, close - start);

            return close;
        }

        int i = start + 1;

        result.Append('"');

        while (i < text.Length)
        {
            char c = text[i];

            result.Append(c);
            i++;

            if (!verbatim && c == '\\' && i < text.Length)
            {
                result.Append(text[i]);
                i++;
            }
            else if (c == '"')
            {
                if (verbatim && i < text.Length && text[i] == '"')
                {
                    result.Append('"');
                    i++;
                    continue;
                }

                break;
            }
            else if (c == '\n' && !verbatim)
            {
                break;
            }
        }

        return i;
    }

    private static int CopyCharacter(string text, int start, StringBuilder result)
    {
        int i = start + 1;

        result.Append('\'');

        while (i < text.Length && i < start + 8)
        {
            char c = text[i];

            result.Append(c);
            i++;

            if (c == '\\' && i < text.Length)
            {
                result.Append(text[i]);
                i++;
            }
            else if (c == '\'')
            {
                break;
            }
        }

        return i;
    }

    private static string Blank(string text)
        => string.Concat(text.Select(static c => c is '\n' or '\r' ? c : ' '));
}
