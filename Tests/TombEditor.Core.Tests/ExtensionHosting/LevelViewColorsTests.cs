using System.Numerics;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Settings;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Rendering;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The colors of the views that extensions read and hear of.
/// </summary>
[TestClass]
public sealed class LevelViewColorsTests
{
    [TestMethod]
    public void AnExtensionReadsTheColors_AndHearsWhenTheUserChangesOne()
    {
        using TombEditorSettingsHost settings = TombEditorSettingsHost.CreateInMemory();
        using var colors = new LevelViewColors(settings.Settings, new ExtensionNotices(new SilentMessages()));
        var heard = new List<LevelColors>();

        colors.Changed += now =>
        {
            heard.Add(now);

            return Task.CompletedTask;
        };

        ColorScheme scheme = ColorScheme.Default;
        Assert.AreEqual((ToVector(scheme.ColorTrigger), ToVector(scheme.ColorFloor), ToVector(scheme.Color2DBackground)), (colors.Current.Trigger, colors.Current.Floor, colors.Current.BackgroundMap));

        // Each color is one of its own.
        Vector3[] all = [.. typeof(LevelColors).GetProperties().Where(static property => property.PropertyType == typeof(Vector3)).Select(property => (Vector3)property.GetValue(colors.Current)!)];
        Assert.AreEqual(13, all.Length);
        Assert.AreEqual(1, all.Count(static color => color == Vector3.Zero), "Only the portals are black.");

        settings.Settings.SetAsync(ThemeSettings.Trigger, "#102030FF").GetAwaiter().GetResult();
        Assert.AreEqual(1, heard.Count);
        Assert.AreEqual(new Vector3(0x10, 0x20, 0x30) / 255.0f, heard[0].Trigger);
        Assert.AreEqual(heard[0], colors.Current);

        settings.Settings.SetAsync(ViewportSettings.ShowMoveables, false).GetAwaiter().GetResult();
        Assert.AreEqual(1, heard.Count, "That is no color.");

        colors.Dispose();
        settings.Settings.SetAsync(ThemeSettings.Trigger, ThemeSettings.Trigger.Default).GetAwaiter().GetResult();
        Assert.AreEqual(1, heard.Count);
    }

    private static Vector3 ToVector(Vector4 color)
        => new(color.X, color.Y, color.Z);

    private sealed class SilentMessages : IExtensionMessages
    {
        public void Show(string text, MessageKind kind = MessageKind.Information)
        { }
    }
}
