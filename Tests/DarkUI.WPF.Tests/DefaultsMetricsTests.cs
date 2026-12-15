using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// Every member of <see cref="Defaults"/> and its value go to <c>metrics.json</c> (plan, phase 0). Phase 2c turns the members into
/// <c>Metric_*</c> resources with the same values and checks them against this file, so no size moves while the storage changes.
/// </summary>
[TestClass]
public class DefaultsMetricsTests
{
    private const string GoldenFile = "metrics.json";

    [TestMethod]
    public void EveryDefaultsMember_KeepsItsValue()
    {
        SortedDictionary<string, string> members = ReadMembers();

        GoldenFiles.AssertText(GoldenFile, Serialize(members), nameof(DefaultsMetricsTests));
    }

    [TestMethod]
    public void EveryDefaultsMember_IsAFieldOfAKnownKind()
    {
        // The golden can only pin what it can format; a member of a new kind has to be added to Format on purpose.
        FieldInfo[] fields = typeof(Defaults).GetFields(BindingFlags.Public | BindingFlags.Static);

        Assert.AreEqual(typeof(Defaults).GetMembers(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).Length, fields.Length, "Defaults has a public static member that is not a field, which metrics.json does not pin.");

        foreach (FieldInfo field in fields)
            Assert.IsNotNull(Format(field), field.Name);
    }

    private static SortedDictionary<string, string> ReadMembers()
    {
        var members = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (FieldInfo field in typeof(Defaults).GetFields(BindingFlags.Public | BindingFlags.Static))
            members[field.Name] = Format(field);

        return members;
    }

    private static string Format(FieldInfo field)
    {
        string kind = field.IsLiteral ? "const" : field.IsInitOnly ? "static readonly" : "static mutable";
        string type = field.FieldType.Name;

        // The current theme is mutable: ThemeManager.Apply writes it, so a test that ran before this one would change it. The member is pinned, not its value.
        if (!field.IsLiteral && !field.IsInitOnly)
            return $"{kind} {type}";

        object value = field.GetValue(null) ?? throw new InvalidOperationException($"{field.Name} has no value.");

        string text = value switch
        {
            double number => number.ToString("R", CultureInfo.InvariantCulture),
            bool flag => flag ? "true" : "false",
            Thickness thickness => ElementKit.Format(thickness),
            GridLength length => length.IsAuto ? "Auto" : length.GridUnitType == GridUnitType.Pixel
                ? length.Value.ToString("R", CultureInfo.InvariantCulture)
                : length.ToString(),
            Rect rect => $"{rect.X.ToString("R", CultureInfo.InvariantCulture)},{rect.Y.ToString("R", CultureInfo.InvariantCulture)},{rect.Width.ToString("R", CultureInfo.InvariantCulture)},{rect.Height.ToString("R", CultureInfo.InvariantCulture)}",
            _ => throw new NotSupportedException($"Defaults.{field.Name} is a {field.FieldType.Name}, which metrics.json does not know how to write.")
        };

        return $"{kind} {type} {text}";
    }

    private static string Serialize(SortedDictionary<string, string> members)
    {
        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("count", members.Count);
            writer.WriteStartObject("members");

            foreach ((string name, string value) in members)
                writer.WriteString(name, value);

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
