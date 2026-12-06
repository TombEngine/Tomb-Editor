using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;

namespace DarkUI.WPF.Theming.VsCode;

/// <summary>
/// The default colour expressions of VS Code's workbench colour keys, read once from the embedded vscode-color-defaults.json.
/// </summary>
public sealed class VsCodeColorDefaults
{
    private static readonly Lazy<VsCodeColorDefaults> s_instance = new(Load, true);

    private static int s_accessCount;

    private readonly Dictionary<string, VsCodeColorExpression?[]> _expressions;

    /// <summary>The loaded defaults. The file is parsed on first use; a malformed file throws <see cref="VsCodeColorParseException"/>.</summary>
    public static VsCodeColorDefaults Instance
    {
        get
        {
            Interlocked.Increment(ref s_accessCount);

            return s_instance.Value;
        }
    }

    /// <summary>
    /// The number of times <see cref="Instance"/> was read. A built-in theme never needs the defaults (its values are the literals of the token table), so a
    /// test reads this number before and after applying one to show that the startup path leaves the 3,247-line file alone.
    /// </summary>
    public static int AccessCount => Volatile.Read(ref s_accessCount);

    /// <summary>Every registered colour key.</summary>
    public IReadOnlyCollection<string> Keys => _expressions.Keys;

    private VsCodeColorDefaults(Dictionary<string, VsCodeColorExpression?[]> expressions)
        => _expressions = expressions;

    /// <summary>Whether the key is a registered VS Code colour key.</summary>
    public bool Contains(string key)
        => _expressions.ContainsKey(key);

    /// <summary>
    /// The default expression of the key for the theme kind, or <see langword="null"/> when the key is unknown or has no default there.
    /// </summary>
    public VsCodeColorExpression? GetExpression(string key, VsCodeThemeKind kind)
        => _expressions.TryGetValue(key, out var perKind) ? perKind[(int)kind] : null;

    private static VsCodeColorDefaults Load()
    {
        var assembly = typeof(VsCodeColorDefaults).Assembly;
        string resourceName = assembly.GetManifestResourceNames().Single(name => name.EndsWith("vscode-color-defaults.json", StringComparison.Ordinal));

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException("The embedded VS Code colour defaults are missing.", resourceName);
        using var document = JsonDocument.Parse(stream);

        string[] kindNames = ["dark", "light", "hcDark", "hcLight"];
        var expressions = new Dictionary<string, VsCodeColorExpression?[]>(StringComparer.Ordinal);

        foreach (var color in document.RootElement.GetProperty("colors").EnumerateObject())
        {
            var perKind = new VsCodeColorExpression?[kindNames.Length];

            for (int i = 0; i < kindNames.Length; i++)
            {
                if (color.Value.TryGetProperty(kindNames[i], out var value) && value.ValueKind == JsonValueKind.String)
                    perKind[i] = VsCodeColorExpressionParser.Parse(value.GetString() ?? string.Empty);
            }

            expressions[color.Name] = perKind;
        }

        return new VsCodeColorDefaults(expressions);
    }
}
