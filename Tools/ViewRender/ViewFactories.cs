using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombLib.LevelData;
using TombLib.Updates;
using TombLib.Utils;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Features.About;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.ViewModels;
using TombLib.WPF.Views;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Options;

namespace ViewRender;

/// <summary>
/// Makes the views whose constructor needs a value that the tool can only invent: the About window takes its artwork. The values are fixed, so two renders of one build draw the
/// same bytes.
/// </summary>
internal static class ViewFactories
{
    private static readonly Dictionary<string, Func<FrameworkElement>> s_factories = new(StringComparer.Ordinal)
    {
        [typeof(AboutWindow).FullName ?? nameof(AboutWindow)] = MakeAboutWindow,
        [typeof(OptionsWindow).FullName ?? nameof(OptionsWindow)] = MakeOptionsWindow
    };

    /// <summary>Gets the scenarios of a view: the states that the view has to be put in to show what it hides behind an overlay in the state it is made in.</summary>
    /// <param name="type">The type of the view.</param>
    /// <returns>The names of the scenarios, none for most views.</returns>
    public static IEnumerable<string> Scenarios(Type type)
        => type == typeof(WadTreeView) ? ["content"] : [];

    /// <summary>Puts a view in a scenario.</summary>
    /// <param name="view">The view, as it is made.</param>
    /// <param name="scenario">A name that <see cref="Scenarios"/> gave for the type of the view.</param>
    public static void ApplyScenario(FrameworkElement view, string scenario)
    {
        // The wad tree shows an empty state over its content until a wad is loaded; the scenario shows the content, with the search row hidden as it is until the search button is used.
        if (view is WadTreeView && scenario == "content")
        {
            ((UIElement)(view.FindName("contentPanel") ?? throw new InvalidOperationException("No contentPanel."))).Visibility = Visibility.Visible;
            ((UIElement)(view.FindName("emptyPanel") ?? throw new InvalidOperationException("No emptyPanel."))).Visibility = Visibility.Collapsed;
        }
        else
        {
            throw new InvalidOperationException("The view " + view.GetType().Name + " has no scenario " + scenario + ".");
        }
    }

    /// <summary>Tells whether a view has a factory.</summary>
    /// <param name="type">The type of the view.</param>
    /// <returns><see langword="true"/> when <see cref="Create"/> makes it.</returns>
    public static bool Has(Type type)
        => type.FullName is { } name && s_factories.ContainsKey(name);

    /// <summary>Makes the view model of a view whose view model needs more than the convention of the tool can give it.</summary>
    /// <param name="view">The type of the view.</param>
    /// <returns>The view model, or <see langword="null"/> for a view that has none of this kind.</returns>
    public static object? TryMakeViewModel(Type view)
        => view == typeof(MaterialEditorWindow) ? MakeMaterialEditorModel() : null;

    /// <summary>Makes a view.</summary>
    /// <param name="type">The type of the view; <see cref="Has"/> is <see langword="true"/> for it.</param>
    /// <returns>The view.</returns>
    public static FrameworkElement Create(Type type)
        => s_factories[type.FullName ?? string.Empty]();

    // The window shows the version of the entry assembly, which the file version of the tool decides (and a build of a later commit may carry the hash of the commit), so the text is
    // set here: the picture then does not depend on the build.
    private static DockPanel MakeAboutWindow()
    {
        var window = new AboutWindow(MakeArtwork(), SuiteApp.TombIDE);

        if (window.FindName("versionText") is System.Windows.Controls.TextBlock version)
            version.Text = "Version 1.0.0 (.NET 10, 64-bit)";

        return HostContent(window);
    }

    // A window that is not shown has no visual tree of its own, so it would be drawn as an empty picture: its content is drawn instead, in a panel of the size of the window (the size
    // that it states, or the size that its content asks for), with the resources and the data context of the window. The frame that the window style draws around the content (the
    // border, the caption and its buttons) is not part of the picture.
    private static DockPanel HostContent(Window window)
    {
        var content = (FrameworkElement)(window.Content ?? throw new InvalidOperationException("The window has no content."));
        var host = new DockPanel { Background = window.Background, UseLayoutRounding = true, DataContext = window.DataContext };

        window.Content = null;
        host.Resources.MergedDictionaries.Add(window.Resources);
        host.Children.Add(content);

        if (window.SizeToContent == SizeToContent.Manual)
        {
            host.Width = window.Width;
            host.Height = window.Height;
        }
        else
        {
            host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            host.Width = Math.Ceiling(host.DesiredSize.Width);
            host.Height = Math.Ceiling(host.DesiredSize.Height);
        }

        return host;
    }

    // The Options window over a registry of a few settings of each kind, and a user file that changes one of them: the page shows the groups, a toggle, a number with a range, a font, a
    // list, the marker of a modified setting and its reset button. The files are in a folder of the temporary folder that belongs to the process.
    private static DockPanel MakeOptionsWindow()
    {
        string folder = Path.Combine(Path.GetTempPath(), "ViewRender-options", Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        string userFile = Path.Combine(folder, "user", "settings.json");

        _ = Directory.CreateDirectory(Path.GetDirectoryName(userFile) ?? folder);

        // The stores are files; the folder goes when the process ends (a folder that a store still holds open is left for the next cleanup of the temporary folder).
        AppDomain.CurrentDomain.ProcessExit += (_, _) => DeleteFolder(folder);
        File.WriteAllText(userFile, """{ "editor.undoStackSize": 512 }""");

        SettingDescriptor<bool> wrap = new("editor.wordWrap", "Editor/View", false, new("~T.wrap.Title", "Word wrap"), new("~T.wrap.Description", "Continues a long line on the next row."), SettingScopes.UserAndProject);
        SettingDescriptor<int> undo = new(
            "editor.undoStackSize", "Editor/Typing", 256, new("~T.undo.Title", "Undo steps"), new("~T.undo.Description", "How many steps."), SettingScopes.User,
            new SettingEditorHint.Range(16, 1024, 16), static value => value is < 16 or > 1024 ? "Between 16 and 1,024." : null);
        SettingDescriptor<string> family = new("editor.fontFamily", "Editor/Font", "Consolas", new("~T.font.Title", "Font family"), new("~T.font.Description", "The font."), SettingScopes.UserAndProject, new SettingEditorHint.Font());
        SettingDescriptor<string> size = new(
            "editor.minimap.size",
            "Editor/Minimap",
            "proportional",
            new("~T.size.Title", "Size"),
            new("~T.size.Description", "How much of its height."),
            SettingScopes.UserAndProject,
            new SettingEditorHint.Choice(["proportional", "fill"], [new("~T.size.Choice.proportional", "Proportional"), new("~T.size.Choice.fill", "Fill")]));
        SettingDescriptor<bool> autoSave = new("documents.autoSave", "Documents", false, new("~T.save.Title", "Save files automatically"), new("~T.save.Description", "Saves a changed file shortly after you stop typing."));

        var registry = new SettingsRegistry();

        _ = registry.Register([wrap, undo, family, size, autoSave]);

        var user = new WorkbenchSettingsStore(userFile);
        var project = new WorkbenchSettingsStore(Path.Combine(folder, "project", ".tide", "settings.json"));

        // The stores load on the pool; the UI thread must not wait for them with its own synchronization context.
        Task.Run(async () =>
        {
            await user.LoadAsync();
            await project.LoadAsync();
        }).GetAwaiter().GetResult();

        var model = new OptionsViewModel(registry, new SettingsService(registry, user, project), new LocalizationService());

        model.SelectedPage = model.Pages.First(static page => page.Id == "Editor");

        return HostContent(new OptionsWindow(model, new Size(900.0, 640.0), null));
    }

    private static void DeleteFolder(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);

            // The folder of the tool is empty when no other process of a run still has its own.
            string parent = Path.GetDirectoryName(folder) ?? folder;

            if (Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any())
                Directory.Delete(parent);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Left behind; it is below the temporary folder and holds nothing of the user.
        }
    }

    // A banner of the size of the artwork of the editors (630 by 200), with a fixed gradient and a darker band at the bottom.
    private static BitmapSource MakeArtwork()
    {
        const int width = 630;
        const int height = 200;
        var pixels = new byte[width * height * 4];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int offset = ((y * width) + x) * 4;
                bool band = y > height - 24;

                pixels[offset] = (byte)(band ? 40 : 60 + (x * 120 / width));
                pixels[offset + 1] = (byte)(band ? 30 : 50 + (y * 100 / height));
                pixels[offset + 2] = (byte)(band ? 20 : 90 + ((x + y) % 64));
                pixels[offset + 3] = 255;
            }
        }

        BitmapSource bitmap = BitmapSource.Create(width, height, 96.0, 96.0, PixelFormats.Bgra32, null, pixels, width * 4);

        bitmap.Freeze();

        return bitmap;
    }

    // Two textures with no file behind them, and a storage that has no sidecar: the editor then shows the seven map rows of a new material and the properties of the first type.
    private static MaterialEditorWindowViewModel MakeMaterialEditorModel()
        => new([new RenderTexture("first.png"), new RenderTexture("second.png")], storage: new RenderMaterialStorage(), messages: new SilentMessages(), localization: new LocalizationService());

    private sealed class RenderTexture : Texture
    {
        public RenderTexture(string path)
            => AbsolutePath = path;

        public override Texture Clone()
            => new RenderTexture(AbsolutePath);
    }

    private sealed class RenderMaterialStorage : IMaterialEditorStorage
    {
        public MaterialData Load(Texture texture, string texturePath)
            => new() { ColorMap = texturePath };

        public string? Save(string texturePath, MaterialData material)
            => null;
    }

    private sealed class SilentMessages : IMessageService
    {
        public void ShowInformation(string message, string caption = "Information")
        { }

        public void ShowError(string message, string caption = "Error")
        { }

        public bool ShowConfirmation(string message, string caption = "Are you sure?", bool? defaultValue = null, bool isRisky = false)
            => true;

        public T ShowConfirmation<T>(string message, string caption, T yesValue, T noValue, T? cancelValue = null, T? defaultValue = null, bool isRisky = false)
            where T : struct
            => yesValue;
    }
}
