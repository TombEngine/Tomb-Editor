using System.IO;
using DarkUI.WPF;
using DarkUI.WPF.Tests.Infrastructure;

// Draws the Dark A/B gallery of DarkUI.WPF into a folder. Usage: DarkUiAbRender --output <folder> [--themes Dark,Black,Light,WinRoomEdit]
// The gallery code is linked from Tests/DarkUI.WPF.Tests/Infrastructure, so the baseline commit and the change draw the same gallery.
string? output = null;
Theme[] themes = AbGallery.DefaultThemes;

for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--output" when i + 1 < args.Length:
            output = args[++i];
            break;

        case "--themes" when i + 1 < args.Length:
            themes = [.. args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Enum.Parse<Theme>)];
            break;

        default:
            Console.Error.WriteLine("Unknown or incomplete argument: " + args[i]);

            return 2;
    }
}

if (output is null)
{
    Console.Error.WriteLine("Usage: DarkUiAbRender --output <folder> [--themes Dark,Black,Light,WinRoomEdit]");

    return 2;
}

foreach (string path in AbGallery.RenderTo(Path.GetFullPath(output), themes))
    Console.WriteLine(path);

return 0;
