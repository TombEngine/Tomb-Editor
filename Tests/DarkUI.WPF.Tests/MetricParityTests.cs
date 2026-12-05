using System.Globalization;
using System.Reflection;
using System.Windows;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// Every member of <see cref="Defaults"/> has a <c>Metric_*</c> resource with the same value, and every <c>Metric_*</c> resource of
/// <c>Dictionaries/Metrics.xaml</c> maps back to a member or to a listed literal of a style (plan, section 3.9). The corner radius tokens are new and are all zero until
/// the templates use them.
/// </summary>
[TestClass]
public class MetricParityTests
{
    private const string MetricsSource = "pack://application:,,,/DarkUI.WPF;component/Dictionaries/Metrics.xaml";
    private const string CornerRadiusPrefix = "Metric_CornerRadius_";

    // Sizes that a style had as a literal. They have no member in Defaults, which is not extended.
    private static readonly Dictionary<string, string> s_additionalMetrics = new(StringComparer.Ordinal)
    {
        ["Metric_Button_LargeIconOnly_Size"] = "40",
        ["Metric_Button_LargeIconOnly_IconSize"] = "24",
        ["Metric_Button_LargeIconOnly_Padding"] = "6,6,6,6"
    };

    private static readonly string[] s_cornerRadiusTokens = ["Control", "Input", "ListItem", "Popup", "Tab", "ScrollThumb", "Focus"];

    [TestMethod]
    public void EveryDefaultsMember_HasAMetricWithTheSameValue()
    {
        DarkUiTestHost.Run(() =>
        {
            ResourceDictionary metrics = LoadMetrics();

            foreach (FieldInfo field in ReadMembers())
            {
                string key = "Metric_" + field.Name;

                Assert.IsTrue(metrics.Contains(key), $"Defaults.{field.Name} has no resource {key}.");
                Assert.AreEqual(Describe(field.GetValue(null)), Describe(metrics[key]), key);
                Assert.AreEqual(field.FieldType, metrics[key]!.GetType(), key);
            }
        });
    }

    [TestMethod]
    public void EveryMetric_MapsBackToDefaults_OrIsACornerRadiusToken()
    {
        DarkUiTestHost.Run(() =>
        {
            ResourceDictionary metrics = LoadMetrics();
            var members = ReadMembers().Select(field => "Metric_" + field.Name).ToHashSet(StringComparer.Ordinal);

            foreach (string key in metrics.Keys.Cast<string>())
            {
                Assert.IsTrue(key.StartsWith("Metric_", StringComparison.Ordinal), $"{key} does not start with Metric_.");
                Assert.IsTrue(members.Contains(key) || s_additionalMetrics.ContainsKey(key) || IsCornerRadiusToken(key), $"{key} maps to no member of Defaults.");
            }
        });
    }

    [TestMethod]
    public void AdditionalMetrics_KeepTheirValue()
    {
        DarkUiTestHost.Run(() =>
        {
            ResourceDictionary metrics = LoadMetrics();

            foreach ((string key, string value) in s_additionalMetrics)
                Assert.AreEqual(value, Describe(metrics[key]), key);
        });
    }

    [TestMethod]
    public void CornerRadiusTokens_ExistAndAreSquare()
    {
        DarkUiTestHost.Run(() =>
        {
            ResourceDictionary metrics = LoadMetrics();

            foreach (string token in s_cornerRadiusTokens)
            {
                var radius = (CornerRadius)metrics[CornerRadiusPrefix + token];

                Assert.AreEqual(new CornerRadius(0), radius, token);
            }
        });
    }

    [TestMethod]
    public void MetricsDictionary_IsMergedIntoTheTheme()
    {
        DarkUiTestHost.Run(() =>
        {
            foreach (FieldInfo field in ReadMembers())
                Assert.IsNotNull(Application.Current.TryFindResource("Metric_" + field.Name), field.Name);
        });
    }

    private static ResourceDictionary LoadMetrics()
        => new() { Source = new Uri(MetricsSource, UriKind.Absolute) };

    private static List<FieldInfo> ReadMembers()
        => typeof(Defaults).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral || field.IsInitOnly)
            .ToList();

    private static bool IsCornerRadiusToken(string key)
        => key.StartsWith(CornerRadiusPrefix, StringComparison.Ordinal) && s_cornerRadiusTokens.Contains(key[CornerRadiusPrefix.Length..]);

    private static string Describe(object? value)
        => value switch
        {
            double number => number.ToString("R", CultureInfo.InvariantCulture),
            bool flag => flag ? "true" : "false",
            Thickness thickness => ElementKit.Format(thickness),
            GridLength length => length.IsAuto ? "Auto" : length.Value.ToString("R", CultureInfo.InvariantCulture) + length.GridUnitType,
            Rect rect => $"{rect.X},{rect.Y},{rect.Width},{rect.Height}",
            _ => throw new NotSupportedException($"{value?.GetType().Name ?? "null"} is not a metric type.")
        };
}
