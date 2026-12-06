using System.Text.RegularExpressions;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// Finds the files of the product that read a DarkUI resource key: a resource reference in XAML or a string literal in C#. The reader guard of
/// DarkUI.WPF and the <c>consumers</c> column of the token table use the same scan.
/// </summary>
internal static partial class ResourceKeyReads
{
    /// <summary>The folder of DarkUI.WPF.</summary>
    public const string ProductFolder = "DarkUI/DarkUI.WPF";

    // The palette files define keys, and the parity reference of the Dark palette (DarkColors, deleted after R3d) still names the old ones.
    private static readonly string[] s_paletteFiles =
    [
        "DarkUI/DarkUI.WPF/Dictionaries/DarkColors.xaml",
        "DarkUI/DarkUI.WPF/Dictionaries/DarkColors.xaml.cs",
        "DarkUI/DarkUI.WPF/Dictionaries/BlackColors.xaml",
        "DarkUI/DarkUI.WPF/Dictionaries/LightColors.xaml",
        "DarkUI/DarkUI.WPF/ClassicRoomEdit/ClassicColors.xaml",
        "DarkUI/DarkUI.WPF/Dictionaries/DesignTime.xaml"
    ];

    /// <summary>The files of DarkUI.WPF that draw: without the palette files that define the keys, and without the theming code that names them.</summary>
    public static IEnumerable<SourceFile> DarkUiFiles()
        => SourceScanner.FilesBelow(ProductFolder).Where(static file => IsReader(file));

    /// <summary>Every file of the product that can read a key: DarkUI.WPF without its palette and theming files, and the hosts.</summary>
    public static IEnumerable<SourceFile> ProductFiles()
        => SourceScanner.Files.Where(static file => IsReader(file));

    /// <summary>
    /// The keys that a file reads: a resource reference in XAML, a string literal in C#. A definition with <c>x:Key</c> is not a read. An AvalonDock
    /// brush that the dock reads by its member, <c>{x:Static ... ResourceKeys.Member}</c>, is reported as <c>[ResourceKeys.Member]</c>.
    /// </summary>
    public static IEnumerable<string> ReadKeys(SourceFile file)
    {
        if (!file.IsXaml)
            return KeyLiteral().Matches(file.Code).Select(static match => match.Groups["key"].Value);

        return ResourceReference().Matches(file.Code).Select(static match => match.Groups["key"].Value)
            .Concat(DockMember().Matches(file.Code).Select(static match => $"[ResourceKeys.{match.Groups["member"].Value}]"));
    }

    /// <summary>Gets the keys that stand for a token: its colour and brush keys, and the old alias keys that point to it.</summary>
    public static IReadOnlyList<string> KeysOf(TokenTable table, string tokenName)
    {
        var keys = new List<string> { tokenName, ThemeDictionaryBuilder.BrushKey(tokenName) };

        keys.AddRange(table.Aliases.Where(alias => alias.Target == tokenName).Select(static alias => alias.Key));

        return keys;
    }

    private static bool IsReader(SourceFile file)
        => !s_paletteFiles.Contains(file.RelativePath, StringComparer.Ordinal)
            && !file.RelativePath.StartsWith($"{ProductFolder}/Theming/", StringComparison.Ordinal);

    [GeneratedRegex(@"\{\s*(?:DynamicResource|StaticResource)\s+(?:ResourceKey\s*=\s*)?(?<key>[A-Za-z]\w*)\s*\}")]
    private static partial Regex ResourceReference();

    [GeneratedRegex(@"ResourceKeys\.(?<member>\w+)\s*\}")]
    private static partial Regex DockMember();

    [GeneratedRegex(@"""(?<key>(?:Brush|Color|Opacity|Dock|DarkUI|DropShadow|Legacy)_?\w*)""")]
    private static partial Regex KeyLiteral();
}
