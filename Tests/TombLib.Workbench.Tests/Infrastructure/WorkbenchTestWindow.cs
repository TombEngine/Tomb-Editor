using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Palette;
using TombLib.Workbench.Surfaces;
using TombLib.Workbench.Wpf.Input;
using TombLib.Workbench.Wpf.Palette;
using TombLib.Workbench.Wpf.Surfaces;

namespace TombLib.Workbench.Tests.Infrastructure;

/// <summary>
/// A window composed the way the studio composes the workbench: the command host, the key bindings and their router, the surface with
/// its emitted menu and toolbar, the palette with its presenter, an editor control and a control that is not an editor. It is the
/// workbench window of the tests: the automated tests and the manual harness use the same one.
/// </summary>
internal sealed class WorkbenchTestWindow : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "workbench-exit-" + Guid.NewGuid().ToString("N"));
    private readonly FocusProbe _probe = new();

    private WorkbenchTestWindow()
    {
        Commands = new CommandHost();
        Palette = new PaletteHost(Commands);
    }

    public Window Window { get; private set; } = null!;

    public CommandHost Commands { get; }

    public PaletteHost Palette { get; }

    public WorkbenchKeyBindings Keys { get; private set; } = null!;

    public WorkbenchKeyRouter Router { get; private set; } = null!;

    public WorkbenchSurface Surface { get; private set; } = null!;

    public Menu Menu { get; private set; } = null!;

    public ToolBarTray Toolbar { get; private set; } = null!;

    public TextBox Editor { get; } = new() { Text = "an editor", Height = 40 };

    public TextBox Plain { get; } = new() { Text = "a text box that is not an editor", Height = 40 };

    public Dictionary<string, int> Runs { get; } = [];

    public WorkbenchPalettePresenter PalettePresenter { get; private set; } = null!;

    /// <summary>Creates the window and shows it where the screen cannot see it, or on screen for the manual harness.</summary>
    public static WorkbenchTestWindow Create(bool onScreen = false)
    {
        var composed = new WorkbenchTestWindow();

        composed.Compose(onScreen);

        return composed;
    }

    /// <summary>Tells the key bindings which control has the keyboard focus, for the tests: the real focus needs an active window.</summary>
    public void Focus(DependencyObject element)
        => _probe.Focused = element;

    /// <summary>Raises a key down on a control the way the keyboard does, so it travels from the control up through the window.</summary>
    /// <returns><see langword="true"/> when something consumed the key, <see langword="false"/> when it fell through to the control.</returns>
    public bool PressKey(UIElement target, Key key)
    {
        PresentationSource source = PresentationSource.FromVisual(Window) ?? throw new InvalidOperationException("The window has no presentation source.");
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };

        target.RaiseEvent(e);

        return e.Handled;
    }

    public int RunsOf(string id)
        => Runs.GetValueOrDefault(id);

    public void Dispose()
    {
        PalettePresenter.Dispose();
        Router.Dispose();
        Surface.Dispose();
        Palette.Dispose();
        Commands.Dispose();
        Window.Close();

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }

    private static CommandDescriptor Command(string id, string title, string category, string menu, string? toolbar, string? icon, Func<string?>? available = null, Action? run = null)
    {
        CommandDescriptor descriptor = CommandDescriptor
            .CreateWithoutResult(id, CommandKind.Action, (_, _) =>
            {
                run?.Invoke();

                return Task.CompletedTask;
            })
            .WithTitle(title)
            .WithCategory(category)
            .WithAccessKey(title[0])
            .WithMenuPlacement(menu);

        if (toolbar is not null)
            descriptor = descriptor.WithToolbarPlacement(toolbar);

        if (icon is not null)
            descriptor = descriptor.WithIcon(icon);

        return available is null ? descriptor : descriptor.WithAvailability(available);
    }

    private void Compose(bool onScreen)
    {
        Commands.Register(
            "exit",
            [
                Command("file.save", "Save", "File", "File", "Main", "General/Import", run: () => Count("file.save")),
                Command("build.run", "Build", "Build", "Build", "Main", "Actions/DrawObjects", run: () => Count("build.run")),
                Command("edit.comment", "Comment Lines", "Edit", "Edit", null, null, run: () => Count("edit.comment")),
                Command("edit.cut", "Cut", "Edit", "Edit", null, null, available: () => "Nothing is selected.", run: () => Count("edit.cut"))
            ]);

        var palette = new PaletteCommands(() => Palette);

        Commands.Register(palette);

        WorkbenchKeyBinding[] declarations =
        [
            WorkbenchKeyBinding.Create("file.save", KeyScope.Global, new KeyStroke(KeyCode.F2, KeyModifiers.None)),
            WorkbenchKeyBinding.Create("build.run", KeyScope.Global, new KeyStroke(KeyCode.F5, KeyModifiers.None)),
            WorkbenchKeyBinding.Create("edit.comment", KeyScope.Editor, new KeyStroke(KeyCode.F6, KeyModifiers.None)),
            WorkbenchKeyBinding.Create("edit.cut", KeyScope.Editor, new KeyStroke(KeyCode.F7, KeyModifiers.None)),
            .. palette.CreateKeyBindings(PrimaryModifierProfile.Windows)
        ];

        Keys = WorkbenchKeyBindings.CreateAsync(
                Commands,
                declarations,
                Path.Combine(_folder, "keybindings.json"),
                _probe,
                new WorkbenchKeyBindingsOptions { Dispatcher = UiDispatcher.FromCurrent() })
            .GetAwaiter()
            .GetResult();

        Palette.GetShortcutText = Keys.GetDisplayText;
        EditorKeyScope.SetIsEditor(Editor, true);

        Surface = new WorkbenchSurface(Commands, Keys);

        var emitter = new WorkbenchSurfaceEmitter(Surface, new WorkbenchIconFactory());

        Menu = emitter.CreateMenu();
        Toolbar = emitter.CreateToolbarTray("Main");

        var body = new StackPanel();

        body.Children.Add(Editor);
        body.Children.Add(Plain);

        var layout = new DockPanel { LastChildFill = true };
        var top = new StackPanel();

        top.Children.Add(Menu);
        top.Children.Add(Toolbar);
        DockPanel.SetDock(top, Dock.Top);
        layout.Children.Add(top);
        layout.Children.Add(body);

        Window = new Window
        {
            Title = "Workbench exit window",
            Content = layout,
            Width = 640,
            Height = 360,
            Left = onScreen ? 100 : -10000,
            Top = onScreen ? 100 : -10000,
            ShowActivated = onScreen,
            ShowInTaskbar = onScreen
        };

        Window.SetResourceReference(Control.BackgroundProperty, "Brush_Background");
        Window.Show();

        Router = new WorkbenchKeyRouter(Keys);
        Router.Attach(Window);
        PalettePresenter = new WorkbenchPalettePresenter(Palette, layout);
    }

    private void Count(string id)
        => Runs[id] = Runs.GetValueOrDefault(id) + 1;

    private sealed class FocusProbe : IEditorFocusProbe
    {
        public DependencyObject? Focused { get; set; }

        public bool IsEditorFocused => Focused is not null && EditorKeyScope.IsInEditor(Focused);
    }
}
