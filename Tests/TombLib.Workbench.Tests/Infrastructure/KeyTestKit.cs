using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombLib.Workbench.Tests.Infrastructure;

/// <summary>A probe a test switches by hand.</summary>
internal sealed class FakeEditorFocus : IEditorFocusProbe
{
    public bool IsEditorFocused { get; set; }

    public bool IsTextFocused { get; set; }
}

/// <summary>An override store that keeps the last snapshot in memory.</summary>
internal sealed class MemoryOverrideStore : IKeyBindingOverrideStore
{
    public KeyBindingOverrides? Saved { get; private set; }

    public Task<KeyBindingOverrides> LoadAsync(CancellationToken cancellationToken)
        => Task.FromResult(Saved?.Clone() ?? new KeyBindingOverrides());

    public Task<bool> SaveAsync(KeyBindingOverrides snapshot, CancellationToken cancellationToken)
    {
        Saved = snapshot.Clone();

        return Task.FromResult(true);
    }
}

/// <summary>A keyboard layout a test switches by hand.</summary>
internal sealed class FakeKeyLayoutSource : IKeyLayoutSource
{
    private KeyLayout _current = KeyLayout.UsQwerty;

    public event EventHandler? Changed;

    public KeyLayout Current
    {
        get => _current;
        set
        {
            _current = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}

/// <summary>Builds a command host whose commands count their runs, and key bindings over it.</summary>
internal sealed class KeyTestKit
{
    public static readonly KeyStroke F5 = new(KeyCode.F5, KeyModifiers.None);
    public static readonly KeyStroke F6 = new(KeyCode.F6, KeyModifiers.None);
    public static readonly KeyStroke F7 = new(KeyCode.F7, KeyModifiers.None);
    public static readonly KeyStroke F8 = new(KeyCode.F8, KeyModifiers.None);
    public static readonly KeyStroke F9 = new(KeyCode.F9, KeyModifiers.None);
    public static readonly KeyStroke F10 = new(KeyCode.F10, KeyModifiers.None);

    public CommandHost Host { get; } = new();

    public FakeEditorFocus Focus { get; } = new();

    public Dictionary<string, int> Runs { get; } = [];

    public bool EditorCommandAvailable { get; set; } = true;

    /// <summary>Where the key of <c>edit.comment</c> is live.</summary>
    public KeyScope CommentScope { get; init; } = KeyScope.Editor;

    /// <summary>The key bindings that <see cref="CreateAsync"/> created last.</summary>
    public WorkbenchKeyBindings Keys { get; set; } = null!;

    /// <summary>The commands: <c>build.run</c> (global, F5), <c>edit.comment</c> (editor, F6), <c>edit.cut</c> (editor, F7, can be made unavailable).</summary>
    public async Task<WorkbenchKeyBindings> CreateAsync(IKeyBindingOverrideStore? store = null, IEnumerable<WorkbenchKeyBinding>? extra = null, string? path = null)
    {
        Host.Register(
            "test",
            [
                Command("build.run"),
                Command("edit.comment"),
                Command("edit.cut").WithAvailability(() => EditorCommandAvailable ? null : "Nothing is selected."),
                Command("view.problems"),
                Command("view.back"),
                Command("view.open"),
                Command("view.middle"),
                Command("tab.next"),
                Command("tab.back")
            ]);

        WorkbenchKeyBinding[] declarations =
        [
            WorkbenchKeyBinding.Create("build.run", KeyScope.Global, F5),
            WorkbenchKeyBinding.Create("edit.comment", CommentScope, F6),
            WorkbenchKeyBinding.Create("edit.cut", KeyScope.Editor, F7),
            WorkbenchKeyBinding.Create("view.problems", KeyScope.Global, F8),
            new("view.back", KeyScope.Global, [new KeyStroke(KeyCode.LeftBracket, KeyModifiers.Alt, KeyStrokeKind.Position)]),
            new("view.open", KeyScope.Global, [new KeyChord(F9, F10)]),
            new("tab.next", KeyScope.Editor, [new KeyChord(F9, F9)]),
            new("tab.back", KeyScope.Global, []),
            .. extra ?? []
        ];

        Keys = path is not null
            ? await WorkbenchKeyBindings.CreateAsync(Host, declarations, path, Focus)
            : await WorkbenchKeyBindings.CreateAsync(Host, declarations, store ?? new MemoryOverrideStore(), Focus);

        return Keys;
    }

    public int RunsOf(string id)
        => Runs.GetValueOrDefault(id);

    private CommandDescriptor Command(string id)
        => CommandDescriptor.CreateWithoutResult(id, CommandKind.Action, (_, _) =>
        {
            Runs[id] = Runs.GetValueOrDefault(id) + 1;

            return Task.CompletedTask;
        }).WithTitle(id);
}
