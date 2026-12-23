using System.Globalization;
using System.Reflection;
using System.Windows;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// Every member of <see cref="Defaults"/> has a <c>Metric_*</c> resource with the same value, and every <c>Metric_*</c> resource of
/// <c>Dictionaries/Metrics.xaml</c> maps back to a member or to a listed literal of a style. The corner radius tokens of the primitives are all zero;
/// the templates read them.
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
        ["Metric_Button_LargeIconOnly_Padding"] = "6,6,6,6",
        ["Metric_OutlineThickness"] = "1,1,1,1",
        ["Metric_InfoBarBand_Padding"] = "6,4,6,4",
        ["Metric_Button_FlatPadding"] = "6,1,6,1",
        ["Metric_CaptionFontSize"] = "11",
        ["Metric_SubtitleFontSize"] = "14",
        ["Metric_DialogButton_Width"] = "75",
        ["Metric_DataGrid_CellButton_Height"] = "20",
        ["Metric_EmptyState_IconSize"] = "24",
        ["Metric_SearchBox_IconSize"] = "14",
        ["Metric_SearchBox_ClearButton_Size"] = "16",
        ["Metric_SearchBox_ClearMark_Size"] = "8",
        ["Metric_Badge_Padding"] = "6,0,6,1",
        ["Metric_Chip_Padding"] = "5,0,5,1",
        ["Metric_SearchBox_IconMargin"] = "2,0,4,0",
        ["Metric_InputControl_TextInset"] = "2",
        ["Metric_InputControl_TextInset_Left"] = "2,0,0,0",
        ["Metric_SearchBox_StatusMargin"] = "6,0,2,0",
        ["Metric_CornerRadius_Badge"] = "8,8,8,8",
        ["Metric_CornerRadius_Chip"] = "3,3,3,3",
        ["Metric_CornerRadius_Tile"] = "3,3,3,3",
        ["Metric_Dock_Caption_MinHeight"] = "23",
        ["Metric_Dock_FloatingCaption_ChromeHeight"] = "18",
        ["Metric_Dock_FloatingCaption_MaximizedChromeHeight"] = "26",
        ["Metric_Dock_CaptionButton_Size"] = "18",
        ["Metric_Dock_CaptionGlyph_IdleOpacity"] = "0.5"
    };

    // Thicknesses that a style built edge by edge from members of Defaults: left, top, right and bottom, null for an edge of 0.
    private static readonly Dictionary<string, (string? Left, string? Top, string? Right, string? Bottom)> s_compositeThicknesses = new(StringComparer.Ordinal)
    {
        ["Metric_BorderThickness_Bottom"] = (null, null, null, "BorderThicknessWidth"),

        ["Metric_BorderThickness_Left"] = ("BorderThicknessWidth", null, null, null),

        ["Metric_BorderThickness_LeftBottom"] = ("BorderThicknessWidth", null, null, "BorderThicknessWidth"),

        ["Metric_BorderThickness_LeftRight"] = ("BorderThicknessWidth", null, "BorderThicknessWidth", null),

        ["Metric_BorderThickness_LeftRightBottom"] = ("BorderThicknessWidth", null, "BorderThicknessWidth", "BorderThicknessWidth"),

        ["Metric_BorderThickness_LeftTop"] = ("BorderThicknessWidth", "BorderThicknessWidth", null, null),

        ["Metric_BorderThickness_LeftTopBottom"] = ("BorderThicknessWidth", "BorderThicknessWidth", null, "BorderThicknessWidth"),

        ["Metric_BorderThickness_LeftTopRight"] = ("BorderThicknessWidth", "BorderThicknessWidth", "BorderThicknessWidth", null),

        ["Metric_BorderThickness_Top"] = (null, "BorderThicknessWidth", null, null),

        ["Metric_BorderThickness_TopRightBottom"] = (null, "BorderThicknessWidth", "BorderThicknessWidth", "BorderThicknessWidth"),

        ["Metric_Button_ContentPadding"] = ("InputControl_LargePaddingWidth", "InputControl_DefaultPaddingWidth", "InputControl_LargePaddingWidth", "InputControl_DefaultPaddingWidth"),

        ["Metric_InputControl_DefaultPadding_Left"] = ("InputControl_DefaultPaddingWidth", null, null, null),

        ["Metric_InputControl_DefaultPadding_LeftRight"] = ("InputControl_DefaultPaddingWidth", null, "InputControl_DefaultPaddingWidth", null),

        ["Metric_InputControl_DefaultPadding_TopBottom"] = (null, "InputControl_DefaultPaddingWidth", null, "InputControl_DefaultPaddingWidth"),

        ["Metric_LargeThickness_LeftRight"] = ("LargeThicknessWidth", null, "LargeThicknessWidth", null),

        ["Metric_MediumThickness_Bottom"] = (null, null, null, "MediumThicknessWidth"),

        ["Metric_MediumThickness_Left"] = ("MediumThicknessWidth", null, null, null),

        ["Metric_MediumThickness_LeftRight"] = ("MediumThicknessWidth", null, "MediumThicknessWidth", null),

        ["Metric_MediumThickness_Right"] = (null, null, "MediumThicknessWidth", null),

        ["Metric_MediumThickness_Top"] = (null, "MediumThicknessWidth", null, null),

        ["Metric_TinyThickness_Left"] = ("TinyThicknessWidth", null, null, null),

        ["Metric_Padding_SmallByLarge"] = ("LargeThicknessWidth", "SmallThicknessWidth", "LargeThicknessWidth", "SmallThicknessWidth"),

        ["Metric_Padding_SmallByMedium"] = ("MediumThicknessWidth", "SmallThicknessWidth", "MediumThicknessWidth", "SmallThicknessWidth"),

        ["Metric_Padding_SmallByTiny"] = ("TinyThicknessWidth", "SmallThicknessWidth", "TinyThicknessWidth", "SmallThicknessWidth"),

        ["Metric_Padding_TinyBySmall"] = ("SmallThicknessWidth", "TinyThicknessWidth", "SmallThicknessWidth", "TinyThicknessWidth"),

        ["Metric_SmallThickness_Left"] = ("SmallThicknessWidth", null, null, null),

        ["Metric_SmallThickness_LeftRight"] = ("SmallThicknessWidth", null, "SmallThicknessWidth", null),

        ["Metric_SmallThickness_Right"] = (null, null, "SmallThicknessWidth", null),

        ["Metric_SmallThickness_Top"] = (null, "SmallThicknessWidth", null, null),

        ["Metric_SmallThickness_TopBottom"] = (null, "SmallThicknessWidth", null, "SmallThicknessWidth"),

        ["Metric_TabControl_SelectedTabOffset_LeftRightBottom"] = ("TabControl_SelectedTabMarginOffset", null, "TabControl_SelectedTabMarginOffset", "TabControl_SelectedTabMarginOffset"),

        ["Metric_TabControl_SelectedTabOffset_LeftTopBottom"] = ("TabControl_SelectedTabMarginOffset", "TabControl_SelectedTabMarginOffset", null, "TabControl_SelectedTabMarginOffset"),

        ["Metric_TabControl_SelectedTabOffset_LeftTopRight"] = ("TabControl_SelectedTabMarginOffset", "TabControl_SelectedTabMarginOffset", "TabControl_SelectedTabMarginOffset", null),

        ["Metric_TabControl_SelectedTabOffset_TopRightBottom"] = (null, "TabControl_SelectedTabMarginOffset", "TabControl_SelectedTabMarginOffset", "TabControl_SelectedTabMarginOffset"),

        ["Metric_TinyThickness_LeftBottom"] = ("TinyThicknessWidth", null, null, "TinyThicknessWidth"),

        ["Metric_TinyThickness_LeftRightBottom"] = ("TinyThicknessWidth", null, "TinyThicknessWidth", "TinyThicknessWidth"),

        ["Metric_TinyThickness_LeftTopBottom"] = ("TinyThicknessWidth", "TinyThicknessWidth", null, "TinyThicknessWidth"),

        ["Metric_TinyThickness_LeftTopRight"] = ("TinyThicknessWidth", "TinyThicknessWidth", "TinyThicknessWidth", null),

        ["Metric_TinyThickness_TopBottom"] = (null, "TinyThicknessWidth", null, "TinyThicknessWidth"),

        ["Metric_TinyThickness_TopRight"] = (null, "TinyThicknessWidth", "TinyThicknessWidth", null),

        ["Metric_TinyThickness_TopRightBottom"] = (null, "TinyThicknessWidth", "TinyThicknessWidth", "TinyThicknessWidth"),

        ["Metric_Window_TitleMargin"] = ("MediumThicknessWidth", null, "TitleBar_ButtonsWidth", null)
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
                Assert.AreEqual(field.FieldType, metrics[key]?.GetType(), key);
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
                Assert.IsTrue(members.Contains(key) || s_additionalMetrics.ContainsKey(key) || s_compositeThicknesses.ContainsKey(key) || IsCornerRadiusToken(key), $"{key} maps to no member of Defaults.");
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
    public void CompositeThicknesses_AreBuiltFromTheirDefaultsMembers()
    {
        DarkUiTestHost.Run(() =>
        {
            ResourceDictionary metrics = LoadMetrics();

            foreach ((string key, var edges) in s_compositeThicknesses)
            {
                var expected = new Thickness(ReadEdge(edges.Left), ReadEdge(edges.Top), ReadEdge(edges.Right), ReadEdge(edges.Bottom));

                Assert.IsTrue(metrics.Contains(key), key);
                Assert.AreEqual(expected, (Thickness)metrics[key], key);
            }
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

    private static double ReadEdge(string? member)
    {
        if (member is null)
            return 0.0;

        return typeof(Defaults).GetField(member, BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is double edge
            ? edge
            : throw new InvalidOperationException($"Defaults.{member} is not a double field.");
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
            CornerRadius radius => $"{radius.TopLeft},{radius.TopRight},{radius.BottomRight},{radius.BottomLeft}",
            _ => throw new NotSupportedException($"{value?.GetType().Name ?? "null"} is not a metric type.")
        };
}
