using System.Globalization;
using System.Text.RegularExpressions;

namespace R8Codemod;

/// <summary>
/// The members of the <c>Defaults</c> class of DarkUI.WPF and the <c>Metric_</c> resource of each (<c>Dictionaries/Metrics.xaml</c>; the key is <c>Metric_</c> plus the
/// name of the member, as <c>MetricParityTests</c> checks). The map is read from those two files, so it cannot drift from them. A member is rewritten only when its
/// resource exists and, for a plain number, holds the same value.
/// </summary>
internal sealed partial class MetricMap
{
    private const string MetricPrefix = "Metric_";

    private readonly Dictionary<string, Decision> _decisions = new(StringComparer.Ordinal);

    private MetricMap()
    {
    }

    /// <summary>Gets the number of members that are rewritten.</summary>
    public int RenamedCount => _decisions.Values.Count(static decision => decision.NewKey is not null);

    /// <summary>Reads the map from the two files of DarkUI.WPF.</summary>
    /// <param name="defaultsPath">The path of the source file of the <c>Defaults</c> class.</param>
    /// <param name="metricsPath">The path of <c>Metrics.xaml</c>.</param>
    public static MetricMap Load(string defaultsPath, string metricsPath)
        => Parse(File.ReadAllText(defaultsPath), File.ReadAllText(metricsPath));

    /// <summary>Reads the map from the text of the two files.</summary>
    public static MetricMap Parse(string defaultsSource, string metricsXaml)
    {
        var map = new MetricMap();
        string code = CommentBlanker.CSharp(defaultsSource);
        string metrics = CommentBlanker.Xaml(metricsXaml);

        var resources = new Dictionary<string, (string Tag, string Value)>(StringComparer.Ordinal);

        foreach (Match match in MetricResource().Matches(metrics))
            resources[match.Groups["key"].Value] = (match.Groups["tag"].Value, match.Groups["value"].Value.Trim());

        foreach (Match match in ReadOnlyMember().Matches(code))
        {
            string name = match.Groups["name"].Value;
            string key = MetricPrefix + name;

            if (!resources.TryGetValue(key, out var resource))
            {
                map._decisions[name] = Decision.Refuse($"the resource {key} does not exist in Metrics.xaml");
                continue;
            }

            string type = match.Groups["type"].Value;
            string resourceType = resource.Tag[(resource.Tag.LastIndexOf(':') + 1)..];

            if (!string.Equals(ClrName(type), resourceType, StringComparison.Ordinal))
            {
                map._decisions[name] = Decision.Refuse($"the type of {key} ({resourceType}) differs from the member ({type})");
                continue;
            }

            if (type == "double" && TryParseNumber(match.Groups["init"].Value, out double declared) && TryParseNumber(resource.Value, out double stored)
                && resource.Tag.EndsWith("Double", StringComparison.Ordinal) && declared != stored)
            {
                map._decisions[name] = Decision.Refuse($"the value of {key} ({resource.Value}) differs from the member ({declared.ToString(CultureInfo.InvariantCulture)})");
                continue;
            }

            map._decisions[name] = Decision.Rename(key);
        }

        foreach (Match match in MutableMember().Matches(code))
            map._decisions[match.Groups["name"].Value] = Decision.Refuse("a mutable member, not a metric");

        return map;
    }

    /// <summary>Gets what the codemod does with a member of <c>Defaults</c>.</summary>
    public Decision Decide(string member)
        => _decisions.TryGetValue(member, out Decision decision) ? decision : Decision.Refuse("not a member of Defaults");

    /// <summary>Gets every member with its decision, in name order.</summary>
    public IEnumerable<KeyValuePair<string, Decision>> All()
        => _decisions.OrderBy(static pair => pair.Key, StringComparer.Ordinal);

    // The CLR name of a C# type, which is how the tag of a resource names it (sys:Double, Thickness).
    private static string ClrName(string type)
        => type switch
        {
            "double" => "Double",
            "float" => "Single",
            "int" => "Int32",
            "long" => "Int64",
            "bool" => "Boolean",
            "string" => "String",
            _ => type[(type.LastIndexOf('.') + 1)..]
        };

    private static bool TryParseNumber(string text, out double number)
        => double.TryParse(text.Trim().TrimEnd('d', 'D', 'f', 'F'), NumberStyles.Float, CultureInfo.InvariantCulture, out number);

    [GeneratedRegex(@"public\s+(?:const|static\s+readonly)\s+(?<type>[\w.<>?]+)\s+(?<name>\w+)\s*=\s*(?<init>[^;]*);")]
    private static partial Regex ReadOnlyMember();

    [GeneratedRegex(@"public\s+static\s+(?!readonly\b|class\b)[\w.<>?]+\s+(?<name>\w+)\s*(?:=|;)")]
    private static partial Regex MutableMember();

    [GeneratedRegex(@"<(?<tag>[\w:.]+)\s+x:Key\s*=\s*""(?<key>Metric_\w+)""\s*(?:>(?<value>[^<]*)</|/?>)")]
    private static partial Regex MetricResource();
}
